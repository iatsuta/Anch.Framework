using System.Collections.Frozen;

namespace Anch.SecuritySystem.SecurityRuleInfo;

/// <summary>Resolves a scope to the client rules it contains.</summary>
public interface IClientSecurityRuleScopeExpander
{
    /// <summary>Returns the client rules of the scope and the implementations they stand for.</summary>
    /// <param name="scope">The scope.</param>
    /// <exception cref="KeyNotFoundException">The scope is not registered.</exception>
    FrozenDictionary<DomainSecurityRule.ClientSecurityRule, DomainSecurityRule> Expand(ClientSecurityRuleScope scope);
}