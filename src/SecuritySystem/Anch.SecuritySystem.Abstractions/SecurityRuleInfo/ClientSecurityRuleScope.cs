namespace Anch.SecuritySystem.SecurityRuleInfo;

/// <summary>
/// Names a set of client rules that are checked together. Scopes are compared by name;
/// the rules of a scope are set with <c>AddClientSecurityRuleScope</c>.
/// </summary>
/// <param name="Name">The unique scope name.</param>
public record ClientSecurityRuleScope(string Name)
{
    /// <summary>The built-in scope that contains all registered client rules.</summary>
    public static ClientSecurityRuleScope Root { get; } = new (nameof(Root));
}