using Anch.SecuritySystem.SecurityRuleInfo;

namespace ExampleApp.Application;

/// <summary>Client rule scopes of the example application.</summary>
public static class ExampleClientSecurityRuleScope
{
    /// <summary>
    /// Client rules that can be checked against any object with a path to a business unit.
    /// Rules based on the current user are left out: they need a path to the user type.
    /// </summary>
    public static ClientSecurityRuleScope TestScope { get; } = new(nameof(TestScope));
}