#!/bin/sh
# Uses the finished jar as another project would.
set -eu
jar=$(realpath "$1")
folder=$(mktemp -d)
cd "$folder"
cat > Use.java <<'JAVA'
import com.o0lp.waitr.WaitRecorder;
import com.o0lp.waitr.WaitTimeoutException;
import com.o0lp.waitr.Waiter;
import java.io.IOException;
import java.time.Duration;

class Use {
    static String read() throws IOException {
        return "Packed";
    }

    public static void main(String[] args) throws IOException {
        var waiter = Waiter.upTo(Duration.ofMillis(20)).every(Duration.ofMillis(5)).describedAs("the order");
        String found = waiter.untilFound(Use::read);
        try (var recorder = WaitRecorder.start()) {
            waiter.until(Use::read, "Shipped"::equals);
            throw new IllegalStateException("The wait ended with " + found + " and " + recorder.waits());
        } catch (WaitTimeoutException error) {
            if (!error.report().toBugReport().contains("Packed")) throw error;
        }
    }
}
JAVA
javac -Xlint:all -Werror -cp "$jar" Use.java
java -cp "$jar:." Use
echo "The package works."
