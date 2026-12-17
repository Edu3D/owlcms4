package app.owlcms.nui.lifting;

import static org.junit.Assert.assertEquals;

import org.junit.Test;

public class AnnouncerRefereeKeysTest {
	@Test
	public void oneButtonPerKeyDownWithOrWithoutPhysicalCode() {
		for (int button = 1; button <= 6; button++) {
			String digit = Integer.toString(button);
			assertEquals(button - 1, AnnouncerContent.refereeButton("Digit" + digit, digit));
			assertEquals(button - 1, AnnouncerContent.refereeButton("Numpad" + digit, ""));
			assertEquals(button - 1, AnnouncerContent.refereeButton("", digit));
			assertEquals(button - 1, AnnouncerContent.refereeButton("Unidentified", digit));
		}
		assertEquals(0, AnnouncerContent.refereeButton("Digit1", "3"));
	}

	@Test
	public void ignoreUnrelatedAndOutOfRangeKeys() {
		for (String key : new String[] { "", "0", "7", "12", "Enter", "F13", " ", "1\n" }) {
			assertEquals(-1, AnnouncerContent.refereeButton("", key));
			assertEquals(-1, AnnouncerContent.refereeButton("Digit" + key, key));
		}
	}
}
