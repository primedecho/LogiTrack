namespace LogiTrack.Tests;

public class ProjectSetupTests
{
    [Test]
    public void TestProjectIsConfigured()
    {
        Assert.That(typeof(Program).Assembly.GetName().Name, Is.EqualTo("LogiTrack.Api"));
    }
}
