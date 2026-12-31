using System.Linq.Expressions;

using Anch.GenericQueryable;
using Anch.GenericRepository;
using Anch.SecuritySystem;
using Anch.SecuritySystem.AvailableSecurity;
using Anch.SecuritySystem.SecurityRuleInfo;
using Anch.Testing.Xunit;

using ExampleApp.Application;
using ExampleApp.Domain;

using Microsoft.Extensions.DependencyInjection;

namespace ExampleApp.IntegrationTests;

/// <summary>
/// Checks the domain-object overloads of the available client rule services:
/// <see cref="IAvailableClientSecurityRuleSource{TDomainObject}"/> (current user) and <see cref="IAvailableClientSecurityRuleSourceFactory{TDomainObject}"/> (any user).
/// </summary>
public abstract class AvailableClientSecurityRuleDomainTests(IServiceProvider rootServiceProvider) : TestBase(rootServiceProvider)
{
    private static readonly string EmployeeViewRule = nameof(Employee) + SecurityRule.View;

    private static readonly string[] TestScopeRules = [nameof(BusinessUnit) + SecurityRule.View, nameof(TestObject) + SecurityRule.View];

    private const string Employee1 = "TestEmployee1";

    private const string Employee2 = "TestEmployee2";

    private const string BusinessUnit1 = "TestBusinessUnit1-Child";

    private const string BusinessUnit2 = "TestBusinessUnit2-Child";

    /// <summary>Loads the employee with the given login and returns the names of the client rules available for it.</summary>
    private Task<string[]> GetRuleNamesAsync(
        string employeeLogin,
        Func<IServiceProvider, Employee, IAsyncEnumerable<DomainSecurityRule.ClientSecurityRule>> getRules,
        CancellationToken ct) =>

        this.GetRuleNamesAsync<Employee>(v => v.Login == employeeLogin, getRules, ct);

    /// <summary>Loads the single object that matches the filter and returns the sorted names of the client rules available for it.</summary>
    private async Task<string[]> GetRuleNamesAsync<TDomainObject>(
        Expression<Func<TDomainObject, bool>> filter,
        Func<IServiceProvider, TDomainObject, IAsyncEnumerable<DomainSecurityRule.ClientSecurityRule>> getRules,
        CancellationToken ct)
        where TDomainObject : class =>

        await this.GetEvaluator<IServiceProvider>().EvaluateAsync(TestingScopeMode.Read, async sp =>
        {
            var domainObject = await sp.GetRequiredService<IQueryableSource>()
                                       .GetQueryable<TDomainObject>()
                                       .Where(filter)
                                       .GenericSingleAsync(ct);

            return await getRules(sp, domainObject).Select(rule => rule.Name).OrderBy(name => name).ToArrayAsync(ct);
        });

    #region IAvailableClientSecurityRuleSource<TDomainObject>

    [AnchFact]
    public async Task GetAvailableSecurityRules_CurrentUserIsObjectOwner_EmployeeViewAvailable(CancellationToken ct)
    {
        // Arrange
        this.AuthManager.For(Employee1).LoginAs();

        // Act
        var result = await this.GetRuleNamesAsync(
            Employee1,
            (sp, employee) => sp.GetRequiredService<IAvailableClientSecurityRuleSource<Employee>>().GetAvailableSecurityRules(employee, ClientSecurityRuleScope.Root),
            ct);

        // Assert
        Assert.Contains(EmployeeViewRule, result);
    }

    [AnchFact]
    public async Task GetAvailableSecurityRules_CurrentUserIsNotObjectOwner_EmployeeViewNotAvailable(CancellationToken ct)
    {
        // Arrange
        this.AuthManager.For(Employee1).LoginAs();

        // Act
        var result = await this.GetRuleNamesAsync(
            Employee2,
            (sp, employee) => sp.GetRequiredService<IAvailableClientSecurityRuleSource<Employee>>().GetAvailableSecurityRules(employee, ClientSecurityRuleScope.Root),
            ct);

        // Assert
        Assert.DoesNotContain(EmployeeViewRule, result);
    }

    #endregion

    #region IAvailableClientSecurityRuleSourceFactory<TDomainObject>

    [AnchFact]
    public async Task Create_CustomUserIsObjectOwner_EmployeeViewAvailable(CancellationToken ct)
    {
        // Arrange: the current user is the root user, the rules are evaluated for another one.

        // Act
        var result = await this.GetRuleNamesAsync(
            Employee2,
            (sp, employee) => sp.GetRequiredService<IAvailableClientSecurityRuleSourceFactory<Employee>>()
                                .Create(Employee2)
                                .GetAvailableSecurityRules(employee, ClientSecurityRuleScope.Root),
            ct);

        // Assert
        Assert.Contains(EmployeeViewRule, result);
    }

    [AnchFact]
    public async Task Create_CustomUserIsNotObjectOwner_EmployeeViewNotAvailable(CancellationToken ct)
    {
        // Arrange: the current user is the root user, the rules are evaluated for another one.

        // Act
        var result = await this.GetRuleNamesAsync(
            Employee1,
            (sp, employee) => sp.GetRequiredService<IAvailableClientSecurityRuleSourceFactory<Employee>>()
                                .Create(Employee2)
                                .GetAvailableSecurityRules(employee, ClientSecurityRuleScope.Root),
            ct);

        // Assert
        Assert.DoesNotContain(EmployeeViewRule, result);
    }

    #endregion

    #region Custom scope

    [AnchFact]
    public async Task GetAvailableSecurityRules_TestScope_CurrentUserHasAccessToTestObject_AllScopeRulesAvailable(CancellationToken ct)
    {
        // Arrange
        this.AuthManager.For(Employee1).LoginAs();

        // Act
        var result = await this.GetRuleNamesAsync<TestObject>(
            v => v.BusinessUnit.Name == BusinessUnit1,
            (sp, testObject) => sp.GetRequiredService<IAvailableClientSecurityRuleSource<TestObject>>()
                                  .GetAvailableSecurityRules(testObject, ExampleClientSecurityRuleScope.TestScope),
            ct);

        // Assert
        Assert.Equal(TestScopeRules, result);
    }

    [AnchFact]
    public async Task GetAvailableSecurityRules_TestScope_CurrentUserHasNoAccessToTestObject_NoRulesAvailable(CancellationToken ct)
    {
        // Arrange
        this.AuthManager.For(Employee1).LoginAs();

        // Act
        var result = await this.GetRuleNamesAsync<TestObject>(
            v => v.BusinessUnit.Name == BusinessUnit2,
            (sp, testObject) => sp.GetRequiredService<IAvailableClientSecurityRuleSource<TestObject>>()
                                  .GetAvailableSecurityRules(testObject, ExampleClientSecurityRuleScope.TestScope),
            ct);

        // Assert
        Assert.Empty(result);
    }

    [AnchFact]
    public async Task Create_TestScope_CustomUserHasAccessToTestObject_AllScopeRulesAvailable(CancellationToken ct)
    {
        // Arrange: the current user is the root user, the rules are evaluated for another one.

        // Act
        var result = await this.GetRuleNamesAsync<TestObject>(
            v => v.BusinessUnit.Name == BusinessUnit2,
            (sp, testObject) => sp.GetRequiredService<IAvailableClientSecurityRuleSourceFactory<TestObject>>()
                                  .Create(Employee2)
                                  .GetAvailableSecurityRules(testObject, ExampleClientSecurityRuleScope.TestScope),
            ct);

        // Assert
        Assert.Equal(TestScopeRules, result);
    }

    [AnchFact]
    public async Task Create_TestScope_CustomUserHasNoAccessToTestObject_NoRulesAvailable(CancellationToken ct)
    {
        // Arrange: the current user is the root user, the rules are evaluated for another one.

        // Act
        var result = await this.GetRuleNamesAsync<TestObject>(
            v => v.BusinessUnit.Name == BusinessUnit1,
            (sp, testObject) => sp.GetRequiredService<IAvailableClientSecurityRuleSourceFactory<TestObject>>()
                                  .Create(Employee2)
                                  .GetAvailableSecurityRules(testObject, ExampleClientSecurityRuleScope.TestScope),
            ct);

        // Assert
        Assert.Empty(result);
    }

    #endregion
}
