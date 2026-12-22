namespace Anch.SecuritySystem.SecurityRuleInfo;

/// <summary>Builds the content of a scope from the rules it is configured with.</summary>
public interface IClientSecurityRuleScopeFactory
{
    /// <summary>Finds the registered client rule for each given rule and binds them to the scope.</summary>
    /// <param name="scope">The scope.</param>
    /// <param name="rules">Client rules, or the implementations of client rules.</param>
    /// <exception cref="InvalidOperationException">A rule does not match exactly one registered client rule.</exception>
    ClientSecurityRuleScopeInfo Create(ClientSecurityRuleScope scope, DomainSecurityRule[] rules);
}