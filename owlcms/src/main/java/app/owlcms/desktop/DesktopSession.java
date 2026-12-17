package app.owlcms.desktop;

import java.io.IOException;
import java.io.InputStream;

/**
 * Private parent/child channel for the desktop edition. Only the launcher owns the
 * write end of stdin. Closing it also works if the launcher exits unexpectedly.
 * MainWrapper passes the inherited handles to a replacement JVM after an import.
 */
public final class DesktopSession {
    private DesktopSession() {
    }

    public static boolean enabled() {
        return Boolean.getBoolean("owlcms.desktop");
    }

    public static void watchLauncher(Runnable stop) {
        Thread.ofPlatform().daemon().name("DesktopLifetime").start(() -> waitForClose(System.in, stop));
    }

    static void waitForClose(InputStream parent, Runnable stop) {
        try {
            while (parent.read() != -1) {
                // There are no commands or credentials on this pipe.
            }
        } catch (IOException disconnected) {
            // A broken Windows pipe also means the parent is gone.
        }
        stop.run();
    }

    public static String readySignal(boolean mqtt) {
        return mqtt ? "OWLCMS-DESKTOP READY MQTT" : "OWLCMS-DESKTOP READY";
    }
}
