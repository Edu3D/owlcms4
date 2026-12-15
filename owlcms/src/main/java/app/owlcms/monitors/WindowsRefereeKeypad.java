package app.owlcms.monitors;

import java.nio.charset.StandardCharsets;
import java.util.UUID;
import java.util.function.Consumer;

import org.eclipse.paho.client.mqttv3.IMqttDeliveryToken;
import org.eclipse.paho.client.mqttv3.MqttAsyncClient;
import org.eclipse.paho.client.mqttv3.MqttCallbackExtended;
import org.eclipse.paho.client.mqttv3.MqttConnectOptions;
import org.eclipse.paho.client.mqttv3.MqttException;
import org.eclipse.paho.client.mqttv3.MqttMessage;
import org.eclipse.paho.client.mqttv3.persist.MemoryPersistence;

import com.sun.jna.Native;
import com.sun.jna.Platform;
import com.sun.jna.Pointer;
import com.sun.jna.Structure;
import com.sun.jna.Structure.FieldOrder;
import com.sun.jna.win32.StdCallLibrary;

/**
 * Optional, separate process on the Windows desktop hosting the USB keypads.
 * Register only dedicated function keys. No keyboard hook or browser focus changes.
 */
public final class WindowsRefereeKeypad {
	private static final int VK_F13 = 0x7C;
	private static final int WM_HOTKEY = 0x0312;
	private static final int MOD_NOREPEAT = 0x4000;
	private static final int BUTTONS = 6;

	interface User32 extends StdCallLibrary {
		boolean RegisterHotKey(Pointer window, int id, int modifiers, int key);
		boolean UnregisterHotKey(Pointer window, int id);
		int GetMessageW(Message message, Pointer window, int min, int max);
	}

	@FieldOrder({ "window", "message", "wParam", "lParam", "time", "x", "y", "reserved" })
	public static class Message extends Structure {
		public Pointer window;
		public int message;
		public Pointer wParam, lParam;
		public int time, x, y, reserved;
	}

	private WindowsRefereeKeypad() {
	}

	static String topic(String platform) {
		if (platform.isBlank() || !platform.equals(platform.strip()) || platform.matches("(?s).*[+#/\\p{Cntrl}].*")) {
			throw new IllegalArgumentException("fop");
		}
		return "owlcms/refbox/decision/" + platform;
	}

	static String vote(int key) {
		int button = key - VK_F13;
		if (button < 0 || button >= BUTTONS) {
			throw new IllegalArgumentException("vk=" + key);
		}
		return (button / 2 + 1) + (button % 2 == 0 ? " good" : " bad");
	}

	public static void main(String[] args) throws Exception {
		if (!Platform.isWindows() || args.length < 1 || args.length > 2) {
			throw new IllegalArgumentException("WindowsRefereeKeypad <fop> [port]");
		}
		String destination = topic(args[0]);
		int port = args.length == 2 ? Integer.parseInt(args[1]) : 1883;
		if (port < 1 || port > 65535) {
			throw new IllegalArgumentException("port");
		}
		MqttConnectOptions options = new MqttConnectOptions();
		options.setAutomaticReconnect(true);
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
		User32 windows = Native.load("user32", User32.class);
		try (MqttAsyncClient client = new MqttAsyncClient("tcp://127.0.0.1:" + port,
		        "keypad-" + UUID.randomUUID(), new MemoryPersistence())) {
			client.setCallback(new MqttCallbackExtended() {
				@Override
				public void connectionLost(Throwable cause) {
					System.err.println("MQTT OFFLINE " + destination);
				}

				@Override
				public void connectComplete(boolean reconnect, String serverURI) {
					System.out.println("MQTT ONLINE " + destination);
				}

				@Override
				public void messageArrived(String topic, MqttMessage message) {
					// Publisher only.
				}

				@Override
				public void deliveryComplete(IMqttDeliveryToken token) {
					// MQTT delivery is not confirmation from FieldOfPlay.
				}
			});
			client.connect(options).waitForCompletion();
			try {
				listen(windows, value -> publish(client, destination, value));
			} finally {
				if (client.isConnected()) {
					client.disconnect().waitForCompletion(1500);
				}
			}
		}
	}

	private static void publish(MqttAsyncClient client, String destination, String value) {
		// Never buffer or replay an offline vote against a later attempt.
		try {
			if (client.isConnected()) {
				client.publish(destination, value.getBytes(StandardCharsets.UTF_8), 0, false);
				return;
			}
		} catch (MqttException e) {
			System.err.println("MQTT error=" + e.getReasonCode());
		}
		System.err.println("DROPPED " + destination);
	}

	static void listen(User32 windows, Consumer<String> send) {
		int registered = 0;
		try {
			// The announcer may be holding any combination of Alt, Ctrl and Shift.
			for (int modifiers = 0; modifiers < 8; modifiers++) {
				for (int button = 0; button < BUTTONS; button++) {
					if (!windows.RegisterHotKey(null, registered + 1, MOD_NOREPEAT | modifiers, VK_F13 + button)) {
						throw new IllegalStateException("RegisterHotKey F" + (13 + button) + " modifiers=" + modifiers);
					}
					registered++;
				}
			}
			System.out.println("READY F13-F18");
			Message message = new Message();
			while (true) {
				int result = windows.GetMessageW(message, null, WM_HOTKEY, WM_HOTKEY);
				if (result == 0) {
					return;
				}
				if (result < 0) {
					throw new IllegalStateException("GetMessageW");
				}
				int id = (int) Pointer.nativeValue(message.wParam);
				if (message.message != WM_HOTKEY || id < 1 || id > registered) {
					continue;
				}
				int key = VK_F13 + (id - 1) % BUTTONS;
				send.accept(vote(key));
			}
		} finally {
			while (registered > 0) {
				windows.UnregisterHotKey(null, registered--);
			}
		}
	}
}
