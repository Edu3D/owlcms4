package app.owlcms.desktop;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertTrue;

import java.io.IOException;
import java.io.InputStream;
import java.io.PipedInputStream;
import java.io.PipedOutputStream;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;

import org.junit.Test;

public class DesktopSessionTest {
    @Test
    public void stopOnlyAfterLauncherClosesItsPipe() throws Exception {
        var exited = new CountDownLatch(1);
        try (var owner = new PipedOutputStream(); var pipe = new PipedInputStream(owner)) {
            var listener = Thread.ofPlatform().daemon().start(() ->
                    DesktopSession.waitForClose(pipe, exited::countDown));
            owner.write(1);
            owner.flush();
            assertEquals(1L, exited.getCount());
            owner.close();
            assertTrue(exited.await(3, TimeUnit.SECONDS));
            listener.join(1000);
        }
    }

    @Test
    public void lostLauncherStopsExactlyOnce() {
        var stops = new AtomicInteger();
        DesktopSession.waitForClose(new InputStream() {
            @Override
            public int read() throws IOException {
                throw new IOException("broken pipe");
            }
        }, stops::incrementAndGet);
        assertEquals(1, stops.get());
    }

    @Test
    public void readySignalIncludesOnlyBrokerStatus() {
        assertEquals("OWLCMS-DESKTOP READY MQTT", DesktopSession.readySignal(true));
        assertEquals("OWLCMS-DESKTOP READY", DesktopSession.readySignal(false));
    }
}
