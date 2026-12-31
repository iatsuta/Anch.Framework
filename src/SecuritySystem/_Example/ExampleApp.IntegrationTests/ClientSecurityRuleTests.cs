using Anch.SecuritySystem;
using Anch.SecuritySystem.AvailableSecurity;
using Anch.SecuritySystem.SecurityRuleInfo;
using Anch.Testing.Xunit;

using ExampleApp.Domain;

namespace ExampleApp.IntegrationTests;

public abstract class ClientSecurityRuleTests(IServiceProvider rootServiceProvider) : TestBase(rootServiceProvider)
{
    [AnchFact]
    public async Task GetAvailableSecurityRules_ReturnsExpectedClientSecurityRules(CancellationToken ct)
    {
        // Arrange
        var expectedResult = new DomainSecurityRule.ClientSecurityRule[]
        {
            new(nameof(BusinessUnit) + SecurityRule.View),
            new(nameof(Employee) + SecurityRule.View),
            new(nameof(TestObject) + SecurityRule.View)
        };

        // Act
        var result = await this.GetEvaluator<IAvailableClientSecurityRuleSource>().EvaluateAsync(TestingScopeMode.Read,
            async availableClientSecurityRuleSource =>
                await availableClientSecurityRuleSource.GetAvailableSecurityRules(ClientSecurityRuleScope.Root).ToArrayAsync(ct));

        // Assert
        Assert.Equivalent(expectedResult, result.OrderBy(v => v.Name), strict: true);
    }
}