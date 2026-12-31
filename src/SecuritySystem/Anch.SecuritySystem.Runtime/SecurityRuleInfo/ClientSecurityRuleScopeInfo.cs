using System.Collections.Frozen;

namespace Anch.SecuritySystem.SecurityRuleInfo;

/// <summary>Binds a scope to the client rules it contains.</summary>
/// <param name="Scope">The scope.</param>
/// <param name="Rules">The client rules of the scope and the implementations they stand for.</param>
public record ClientSecurityRuleScopeInfo(ClientSecurityRuleScope Scope, FrozenDictionary<DomainSecurityRule.ClientSecurityRule, DomainSecurityRule> Rules);