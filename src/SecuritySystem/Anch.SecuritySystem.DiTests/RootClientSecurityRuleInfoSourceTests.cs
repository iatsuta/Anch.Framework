using System.Collections.Frozen;

using Anch.SecuritySystem.SecurityRuleInfo;

using NSubstitute;

namespace Anch.SecuritySystem.DiTests;

public class RootClientSecurityRuleInfoSourceTests
{
    private static readonly DomainSecurityRule.ClientSecurityRule Rule = new("RuleA");

    [Fact]
    public void Create_SameNameWithDifferentImplementations_Throws()
    {
        // Arrange
        var sources = new[] { CreateSource(SecurityRole.Administrator), CreateSource(DomainSecurityRule.CurrentUser) };

        // Act, Assert
        Assert.Throws<ArgumentException>(() => new RootClientSecurityRuleInfoSource(sources));
    }

    [Fact]
    public void Create_SameNameWithSameImplementation_Merged()
    {
        // Arrange
        var sources = new[] { CreateSource(SecurityRole.Administrator), CreateSource(SecurityRole.Administrator) };

        // Act
        var result = new RootClientSecurityRuleInfoSource(sources).Rules;

        // Assert
        Assert.Equal(Rule, Assert.Single(result).Key);
    }

    private static IClientSecurityRuleInfoSource CreateSource(DomainSecurityRule implementation)
    {
        var source = Substitute.For<IClientSecurityRuleInfoSource>();
        source.Rules.Returns(new[] { implementation }.ToFrozenDictionary(_ => Rule));

        return source;
    }
}
