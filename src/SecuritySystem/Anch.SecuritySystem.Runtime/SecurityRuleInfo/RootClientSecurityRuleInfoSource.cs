using System.Collections.Frozen;

using Microsoft.Extensions.DependencyInjection;

namespace Anch.SecuritySystem.SecurityRuleInfo;

/// <summary>Combines all client rule sources.</summary>
public class RootClientSecurityRuleInfoSource(
    [FromKeyedServices(IClientSecurityRuleInfoSource.ElementKey)]
    IEnumerable<IClientSecurityRuleInfoSource> elements)
    : IClientSecurityRuleInfoSource
{
    public FrozenDictionary<DomainSecurityRule.ClientSecurityRule, DomainSecurityRule> Rules { get; } =
        elements.SelectMany(el => el.Rules).Distinct().ToFrozenDictionary(pair => pair.Key, pair => pair.Value);
}
