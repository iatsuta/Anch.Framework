using System.Collections.Frozen;

using Anch.SecuritySystem.SecurityRuleInfo;

using NSubstitute;

namespace Anch.SecuritySystem.DiTests;

public class ClientSecurityRuleScopeFactoryTests
{
    private static readonly ClientSecurityRuleScope Scope = new("TestScope");

    private static readonly DomainSecurityRule SharedImplementation = SecurityRole.Administrator;

    private readonly ClientSecurityRuleScopeFactory factory;

    public ClientSecurityRuleScopeFactoryTests()
    {
        var infoSource = Substitute.For<IClientSecurityRuleInfoSource>();
        infoSource.Rules.Returns(new Dictionary<DomainSecurityRule.ClientSecurityRule, DomainSecurityRule>
        {
            [new("RuleA")] = SharedImplementation,
            [new("RuleB")] = SharedImplementation
        }.ToFrozenDictionary());

        this.factory = new ClientSecurityRuleScopeFactory(infoSource);
    }

    [Fact]
    public void Create_ImplementationSharedBySeveralClientRules_ThrowsWithHintToPassRuleName()
    {
        // Act
        var error = Assert.Throws<InvalidOperationException>(() => this.factory.Create(Scope, [SharedImplementation]));

        // Assert
        Assert.Contains("RuleA", error.Message);
        Assert.Contains("RuleB", error.Message);
        Assert.Contains(nameof(DomainSecurityRule.ClientSecurityRule), error.Message);
    }

    [Fact]
    public void Create_ImplementationSharedBySeveralClientRules_ResolvedByRuleName()
    {
        // Act
        var result = this.factory.Create(Scope, [new DomainSecurityRule.ClientSecurityRule("RuleB")]);

        // Assert
        Assert.Equal("RuleB", Assert.Single(result.Rules).Key.Name);
    }

    [Fact]
    public void Create_SameRulePassedTwice_IncludedOnce()
    {
        // Arrange
        var rule = new DomainSecurityRule.ClientSecurityRule("RuleB");

        // Act
        var result = this.factory.Create(Scope, [rule, rule]);

        // Assert
        Assert.Equal(rule, Assert.Single(result.Rules).Key);
    }
}
