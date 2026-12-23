CertificateTests.Run();
Console.WriteLine("Certificate selection tests passed.");

long ms = 0;
var policy = new BootPolicy(() => ms, delta => ms += delta);
void Expect(bool ok, string name)
{
    if (!ok) throw new Exception($"Failed at {ms} ms: {name}");
    Console.WriteLine($"PASS {name} ({ms} ms)");
    ms = 0;
}

bool UnexpectedProbe() => throw new Exception("Unexpected connection probe");
bool notified = false;
Expect(BootPolicy.ShouldCancel(() => notified, () => { notified = true; return false; }), "logon/stop during an empty WTS snapshot");
Expect(BootPolicy.ShouldCancel(() => true, UnexpectedProbe), "transient logon already recorded");
Expect(BootPolicy.ShouldCancel(() => false, () => true), "any user session blocks login");
Expect(!BootPolicy.ShouldCancel(() => false, () => false), "no notification or signed-in user");
Expect(policy.WaitForStart(() => false, () => true) == BootPolicy.Start.Ready && ms == 10_000, "full quiet period");
Expect(policy.WaitForStart(() => true, UnexpectedProbe) == BootPolicy.Start.Cancelled && ms == 0, "already signed in");
Expect(policy.WaitForStart(() => ms >= 1250, UnexpectedProbe) == BootPolicy.Start.Cancelled && ms == 1250, "logon during wait");
Expect(policy.WaitForStart(() => ms >= 10_000, UnexpectedProbe) == BootPolicy.Start.Cancelled, "logon on boundary");
Expect(policy.WaitForStart(() => ms >= 11_000, () => false) == BootPolicy.Start.Cancelled && ms == 11_000, "logon while listener starts");
bool signedIn = false;
Expect(policy.WaitForStart(() => signedIn, () => signedIn = true) == BootPolicy.Start.Cancelled, "logon during probe");
Expect(policy.WaitForStart(() => false, () => ms >= 12_000) == BootPolicy.Start.Ready && ms == 12_000, "delayed listener");
Expect(policy.WaitForStart(() => false, () => false) == BootPolicy.Start.ListenerTimeout && ms == 70_000, "bounded listener wait");

Expect(policy.WaitForDesktop(2, () => 2, () => false) == BootPolicy.Release.DesktopReady && ms == 1000, "desktop already ready");
Expect(policy.WaitForDesktop(2, () => ms >= 2600 ? 2 : -1, () => false) == BootPolicy.Release.DesktopReady && ms == 2600, "slow desktop");
Expect(policy.WaitForDesktop(2, () => 3, () => false) == BootPolicy.Release.Timeout && ms == 5000, "ignore another desktop");
Expect(policy.WaitForDesktop(2, () => -1, () => false) == BootPolicy.Release.Timeout && ms == 5000, "missing desktop notification");
Expect(policy.WaitForDesktop(2, () => 2, () => ms >= 300) == BootPolicy.Release.Interrupted && ms == 300, "stop or early client exit");
