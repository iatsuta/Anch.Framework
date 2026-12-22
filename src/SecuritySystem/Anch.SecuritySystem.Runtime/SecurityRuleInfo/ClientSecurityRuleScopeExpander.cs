using System.Collections.Frozen;

namespace Anch.SecuritySystem.SecurityRuleInfo;

/// <summary>Resolves scopes from the registered <see cref="ClientSecurityRuleScopeInfo"/>; each scope can be registered only once.</summary>
public class ClientSecurityRuleScopeExpander(IEnumerable<ClientSecurityRuleScopeInfo> infoList) : IClientSecurityRuleScopeExpander
{
    private readonly FrozenDictionary<ClientSecurityRuleScope, ClientSecurityRuleScopeInfo> cache =
        infoList.ToFrozenDictionary(info => info.Scope);

    public FrozenDictionary<DomainSecurityRule.ClientSecurityRule, DomainSecurityRule> Expand(ClientSecurityRuleScope scope) =>
        this.cache.GetValueOrDefault(scope)?.Rules ?? throw new KeyNotFoundException($"Scope '{scope}' not found.");
}