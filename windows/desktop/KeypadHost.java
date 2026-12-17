package app.owlcms.desktop;

import app.owlcms.monitors.LinuxRefereeKeypad;
import app.owlcms.monitors.WindowsRefereeKeypad;

/** Keep the readers isolated from the server and stop them when the launcher closes the pipe. */
public final class KeypadHost {
    private KeypadHost() {
    }

    public static void main(String[] args) throws Exception {
        DesktopSession.watchLauncher(() -> System.exit(0));
        if (args.length == 1 && "F13".equals(args[0])) {
            WindowsRefereeKeypad.main(new String[] {
                    System.getenv("OWLCMS_KEYPAD_FOP"), System.getenv("OWLCMS_MQTTPORT")
            });
        } else {
            LinuxRefereeKeypad.main(args);
        }
    }
}
