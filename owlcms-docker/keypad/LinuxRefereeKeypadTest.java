package app.owlcms.monitors;

import java.io.ByteArrayInputStream;
import java.io.EOFException;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.util.ArrayList;
import java.util.List;

/** Runs with assertions enabled in the Docker builder, without a broker or USB hardware. */
public final class LinuxRefereeKeypadTest {
	public static void main(String[] args) throws Exception {
		assert LinuxRefereeKeypad.wslPositions(new String[] { "0" }).equals(List.of(0));
		assert LinuxRefereeKeypad.wslPositions(new String[] { "1", "3", "7" }).equals(List.of(1, 2, 3));
		for (byte[] bytes : List.of(new byte[0], new byte[] { '!' })) {
			try {
				LinuxRefereeKeypad.checkWslReader(new ByteArrayInputStream(bytes), "7");
				throw new AssertionError("WSL failed to open the input device");
			} catch (IOException expected) {
				assert expected.getMessage().contains("/dev/input/event7");
			}
		}
		var ready = new ByteArrayInputStream(new byte[] { 'R', 13, 10 });
		LinuxRefereeKeypad.checkWslReader(ready, "1");
		assert ready.read() == 13 && ready.read() == 10;
		for (String[] invalid : List.of(new String[0], new String[] { "1", "2" },
		        new String[] { "1", "1", "2" }, new String[] { "../other" }, new String[] { "01" })) {
			try {
				LinuxRefereeKeypad.wslPositions(invalid);
				throw new AssertionError("event");
			} catch (IllegalArgumentException expected) {
				// Reject ambiguous or non-device mappings.
			}
		}
		assert LinuxRefereeKeypad.topic("A").equals("owlcms/refbox/decision/A");
		for (String invalid : List.of("", " A", "+", "#", "A/B", "A\nB")) {
			try {
				LinuxRefereeKeypad.topic(invalid);
				throw new AssertionError(invalid);
			} catch (IllegalArgumentException expected) {
				// Single, explicit platform required.
			}
		}
		var expected = List.of("1 good", "1 bad", "2 good", "2 bad", "3 good", "3 bad");
		for (int[] codes : List.of(new int[] { 2, 3, 4, 5, 6, 7 }, new int[] { 79, 80, 81, 75, 76, 77 })) {
			var data = ByteBuffer.allocate(24 * 26).order(ByteOrder.nativeOrder());
			add(data, 0, 2, 1);
			add(data, 1, 8, 1);
			for (int code : codes) {
				add(data, 1, code, 1);
				add(data, 1, code, 2);
				add(data, 1, code, 2);
				add(data, 1, code, 0);
			}
			for (int i = 0; i <= 3; i++) {
				List<String> votes = new ArrayList<>();
				LinuxRefereeKeypad.read(new ByteArrayInputStream(data.array()), i, votes::add);
				assert votes.equals(i == 0 ? expected : expected.subList(i * 2 - 2, i * 2)) : votes;
			}
		}
		try {
			LinuxRefereeKeypad.read(new ByteArrayInputStream(new byte[23]), 0, v -> {
				throw new AssertionError(v);
			});
			throw new AssertionError("input_event");
		} catch (EOFException truncated) {
			// A partial event must never be treated as a press.
		}
	}

	private static void add(ByteBuffer data, int type, int code, int value) {
		data.putLong(0).putLong(0).putShort((short) type).putShort((short) code).putInt(value);
	}
}
