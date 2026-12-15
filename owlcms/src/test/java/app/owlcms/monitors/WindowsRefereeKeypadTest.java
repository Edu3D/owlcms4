package app.owlcms.monitors;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertThrows;
import static org.junit.Assert.assertTrue;

import java.util.ArrayList;
import java.util.List;

import org.junit.Test;

import com.sun.jna.Pointer;

import app.owlcms.monitors.WindowsRefereeKeypad.Message;
import app.owlcms.monitors.WindowsRefereeKeypad.User32;

public class WindowsRefereeKeypadTest {
	private static class Desktop implements User32 {
		int registered;
		int conflict;
		int next;

		@Override
		public boolean RegisterHotKey(Pointer window, int id, int modifiers, int key) {
			assertEquals(registered + 1, id);
			assertEquals(0x4000 | registered / 6, modifiers);
			assertEquals(0x7C + registered % 6, key);
			if (conflict == id) {
				return false;
			}
			registered++;
			return true;
		}

		@Override
		public boolean UnregisterHotKey(Pointer window, int id) {
			assertEquals(registered--, id);
			return true;
		}

		@Override
		public int GetMessageW(Message message, Pointer window, int min, int max) {
			message.message = 0x0312;
			message.wParam = Pointer.createConstant(next++);
			return next <= 50 ? 1 : 0;
		}
	}

	@Test
	public void onlyDedicatedKeysSendVotesWithOrWithoutModifiers() {
		Desktop desktop = new Desktop();
		List<String> votes = new ArrayList<>();
		WindowsRefereeKeypad.listen(desktop, votes::add);
		assertEquals(0, desktop.registered);
		assertEquals(48, votes.size());
		for (int i = 0; i < 48; i += 6) {
			assertEquals(List.of("1 good", "1 bad", "2 good", "2 bad", "3 good", "3 bad"), votes.subList(i, i + 6));
		}
		assertThrows(IllegalArgumentException.class, () -> WindowsRefereeKeypad.vote('1'));
	}

	@Test
	public void conflictReleasesAllKeysBeforeAcceptingAnyVote() {
		Desktop desktop = new Desktop();
		desktop.conflict = 5;
		List<String> votes = new ArrayList<>();
		assertThrows(IllegalStateException.class, () -> WindowsRefereeKeypad.listen(desktop, votes::add));
		assertEquals(0, desktop.registered);
		assertTrue(votes.isEmpty());
	}

	@Test
	public void requiresAnExplicitSinglePlatform() {
		assertEquals("owlcms/refbox/decision/A", WindowsRefereeKeypad.topic("A"));
		for (String invalid : List.of("", " ", " B", "B/", "+", "#", "A\nB")) {
			assertThrows(IllegalArgumentException.class, () -> WindowsRefereeKeypad.topic(invalid));
		}
	}
}
