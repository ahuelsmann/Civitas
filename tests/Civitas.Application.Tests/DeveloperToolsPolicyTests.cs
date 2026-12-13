using Civitas.Application.Services;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class DeveloperToolsPolicyTests
{
    [Test]
    public void ReleasePolicyReturnsFalseAndBlocksAllDeveloperActions()
    {
        var policy = new DeveloperToolsPolicy(isEnabled: false);
        int invocationCount = 0;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(policy.IsEnabled, Is.False);
            foreach (DeveloperToolAction action in Enum.GetValues<DeveloperToolAction>())
            {
                Assert.That(policy.IsActionAllowed(action), Is.False, $"Expected {action} to be blocked in Release policy.");
                Assert.That(policy.TryExecute(action, () => invocationCount++), Is.False);
            }

            Assert.That(invocationCount, Is.EqualTo(0));
        }
    }

    [Test]
    public void DebugPolicyReturnsTrueAndExecutesAllDeveloperActions()
    {
        var policy = new DeveloperToolsPolicy(isEnabled: true);
        int invocationCount = 0;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(policy.IsEnabled, Is.True);
            foreach (DeveloperToolAction action in Enum.GetValues<DeveloperToolAction>())
            {
                Assert.That(policy.IsActionAllowed(action), Is.True, $"Expected {action} to be allowed in Debug policy.");
                Assert.That(policy.TryExecute(action, () => invocationCount++), Is.True);
            }

            Assert.That(invocationCount, Is.EqualTo(Enum.GetValues<DeveloperToolAction>().Length));
        }
    }

    [Test]
    public void DefaultConstructorMatchesCompileTimeBuildConfiguration()
    {
        var policy = new DeveloperToolsPolicy();

#if DEBUG
        Assert.That(policy.IsEnabled, Is.True);
        Assert.That(DeveloperToolsPolicy.CompileTimeDefaultEnabled, Is.True);
#else
        Assert.That(policy.IsEnabled, Is.False);
        Assert.That(DeveloperToolsPolicy.CompileTimeDefaultEnabled, Is.False);
        Assert.That(policy.TryExecute(DeveloperToolAction.ToggleOverlay, static () => Assert.Fail("Release policy must not invoke dev callback.")), Is.False);
#endif
    }

    [Test]
    public void InvalidActionOrNullCallbackThrowsAppropriateException()
    {
        var policy = new DeveloperToolsPolicy(isEnabled: true);

        Assert.Throws<ArgumentOutOfRangeException>(() => policy.IsActionAllowed((DeveloperToolAction)999));
        Assert.Throws<ArgumentNullException>(() => policy.TryExecute(DeveloperToolAction.ToggleOverlay, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.TryExecute((DeveloperToolAction)999, static () => { }));
    }
}
