package app.owlcms.monitors;

import java.io.EOFException;
import java.io.IOException;
import java.io.InputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.UUID;
import java.util.concurrent.ExecutorCompletionService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.function.Consumer;

import org.eclipse.paho.client.mqttv3.MqttClient;
import org.eclipse.paho.client.mqttv3.MqttConnectOptions;
import org.eclipse.paho.client.mqttv3.MqttException;
import org.eclipse.paho.client.mqttv3.persist.MemoryPersistence;

/** Reads only explicitly assigned referee keypads, in Docker or from the Windows launcher via WSL 2. */
public final class LinuxRefereeKeypad {
	private LinuxRefereeKeypad() {
	}

	static String topic(String platform) {
		if (platform.isBlank() || !platform.equals(platform.strip()) || platform.matches("(?s).*[+#/\\p{Cntrl}].*")) {
			throw new IllegalArgumentException("OWLCMS_KEYPAD_FOP");
		}
		return "owlcms/refbox/decision/" + platform;
	}

	static void read(InputStream input, int referee, Consumer<String> send) throws IOException {
		// 64-bit Linux struct input_event: timeval, type, code, value.
		var event = ByteBuffer.allocate(24).order(ByteOrder.nativeOrder());
		while (true) {
			int count = input.readNBytes(event.array(), 0, event.capacity());
			if (count == 0) {
				return;
			}
			if (count != event.capacity()) {
				throw new EOFException("input_event");
			}
			if (event.getShort(16) != 1 || event.getInt(20) != 1) {
				continue; // Only EV_KEY presses, never release or autorepeat.
			}
			int digit = switch (event.getShort(18)) {
				case 2, 79 -> 1; // KEY_1, KEY_KP1
				case 3, 80 -> 2;
				case 4, 81 -> 3;
				case 5, 75 -> 4;
				case 6, 76 -> 5;
				case 7, 77 -> 6;
				default -> 0;
			};
			int position = (digit + 1) / 2;
			if (digit != 0 && (referee == 0 || referee == position)) {
				send.accept(position + (digit % 2 == 1 ? " good" : " bad"));
			}
		}
	}

	static List<Integer> positions() {
		List<Integer> positions = new ArrayList<>();
		for (int i = 0; i <= 3; i++) {
			if (Files.exists(Path.of("/dev/referee" + i))) {
				positions.add(i);
			}
		}
		if (!positions.equals(List.of(0)) && !positions.equals(List.of(1, 2, 3))) {
			throw new IllegalArgumentException("/dev/referee0 or /dev/referee{1,2,3}");
		}
		return positions;
	}

	static List<Integer> wslPositions(String[] events) {
		if ((events.length != 1 && events.length != 3)
		        || Arrays.stream(events).anyMatch(event -> !event.matches("0|[1-9][0-9]{0,4}"))
		        || Arrays.stream(events).distinct().count() != events.length) {
			throw new IllegalArgumentException("event numbers");
		}
		return events.length == 1 ? List.of(0) : List.of(1, 2, 3);
	}

	private static Process wslReader(String event) throws IOException {
		String distro = System.getenv().getOrDefault("EDU3D_WSL", "Ubuntu");
		String wsl = Path.of(System.getenv("SystemRoot"), "System32", "wsl.exe").toString();
		// Confirm that the selected character device actually opened before reporting READY.
		// Keep the same descriptor for cat, so a reconnect cannot change the device between the checks.
		Process process = new ProcessBuilder(wsl, "--distribution", distro, "--exec",
		        "/bin/sh", "-c", "test -c \"$1\" && exec 3<\"$1\" && printf R && exec /bin/cat <&3",
		        "referee", "/dev/input/event" + event).redirectError(ProcessBuilder.Redirect.INHERIT).start();
		Runtime.getRuntime().addShutdownHook(new Thread(process::destroy));
		return process;
	}

	static void checkWslReader(InputStream input, String event) throws IOException {
		if (input.read() != 'R') {
			throw new IOException("WSL /dev/input/event" + event);
		}
	}

	public static void main(String[] args) throws Exception {
		String destination = topic(System.getenv().getOrDefault("OWLCMS_KEYPAD_FOP", ""));
		boolean windows = System.getProperty("os.name").startsWith("Windows");
		List<Integer> positions = windows ? wslPositions(args) : positions();
		int port = Integer.parseInt(System.getenv().getOrDefault("OWLCMS_MQTTPORT", "1883"));
		MqttConnectOptions options = new MqttConnectOptions();
		options.setCleanSession(true);
		options.setConnectionTimeout(5);
		options.setKeepAliveInterval(5);
		String user = System.getenv("OWLCMS_MQTTUSERNAME");
		String password = System.getenv("OWLCMS_MQTTPASSWORD");
		if (user != null && !user.isBlank()) {
			options.setUserName(user);
			if (password != null) {
				options.setPassword(password.toCharArray());
			}
		}
		try (MqttClient client = new MqttClient("tcp://127.0.0.1:" + port,
		        "keypad-" + UUID.randomUUID(), new MemoryPersistence())) {
			client.setTimeToWait(5000);
			client.connect(options);
			try {
				// Stop all readers if any device or the broker disappears. Never replay a stale vote.
				var readers = new ExecutorCompletionService<Void>(Executors.newThreadPerTaskExecutor(
				        Thread.ofPlatform().daemon().factory()));
				for (int position : positions) {
					readers.submit(() -> {
						String event = windows ? args[positions.indexOf(position)] : null;
						Process process = windows ? wslReader(event) : null;
						try (InputStream input = windows ? process.getInputStream()
						        : Files.newInputStream(Path.of("/dev/referee" + position))) {
							if (windows) {
								checkWslReader(input, event);
							}
							String source = windows ? "/dev/input/event" + event : "/dev/referee" + position;
							System.out.println("READY " + destination + " " + source);
							read(input, position, vote -> {
								try {
									client.publish(destination, vote.getBytes(StandardCharsets.UTF_8), 0, false);
								} catch (MqttException e) {
									throw new IllegalStateException(e);
								}
							});
						} finally {
							if (process != null) {
								process.destroy();
							}
						}
						throw new EOFException("/dev/referee" + position);
					});
				}
				while (client.isConnected()) {
					var stopped = readers.poll(1, TimeUnit.SECONDS);
					if (stopped != null) {
						stopped.get();
					}
				}
				throw new IOException("MQTT OFFLINE");
			} finally {
				if (client.isConnected()) {
					client.disconnect();
				}
			}
		}
	}
}
