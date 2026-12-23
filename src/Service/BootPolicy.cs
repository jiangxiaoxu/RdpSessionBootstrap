// All deadlines use a monotonic clock. The same decisions can be exercised without a live logon.
internal sealed class BootPolicy(Func<long> nowMs, Action<int> wait)
{
    internal enum Start { Ready, Cancelled, ListenerTimeout }
    internal enum Release { DesktopReady, Timeout, Interrupted }

    // Session enumeration is a snapshot. A stop or logon can arrive while it is in progress.
    internal static bool ShouldCancel(Func<bool> notified, Func<bool> anyUser)
        => notified() || anyUser() || notified();

    internal Start WaitForStart(Func<bool> cancelled, Func<bool> listenerReady)
    {
        long deadline = nowMs() + 10_000;
        while (true)
        {
            if (cancelled()) return Start.Cancelled;
            long remaining = deadline - nowMs();
            if (remaining <= 0) break;
            wait((int)Math.Min(remaining, 250));
        }

        deadline = nowMs() + 60_000;
        while (nowMs() < deadline)
        {
            if (cancelled()) return Start.Cancelled;
            if (listenerReady()) return cancelled() ? Start.Cancelled : Start.Ready;
            wait(500);
        }
        return Start.ListenerTimeout;
    }

    internal Release WaitForDesktop(int sessionId, Func<int> readySessionId, Func<bool> interrupted)
    {
        long active = nowMs();
        while (!interrupted())
        {
            long elapsed = nowMs() - active;
            if (elapsed >= 1_000 && readySessionId() == sessionId) return Release.DesktopReady;
            if (elapsed >= 5_000) return Release.Timeout;
            wait(100);
        }
        return Release.Interrupted;
    }
}
