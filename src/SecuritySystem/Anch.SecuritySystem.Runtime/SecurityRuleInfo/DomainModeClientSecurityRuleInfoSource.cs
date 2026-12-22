using System.Collections.Frozen;

namespace Anch.SecuritySystem.SecurityRuleInfo;

/// <summary>Exposes the domain type modes as client rules.</summary>
public class DomainModeClientSecurityRuleInfoSource(IClientSecurityRuleNameExtractor clientSecurityRuleNameExtractor, IClientDomainModeSecurityRuleSource clientDomainModeSecurityRuleSource)
    : IClientSecurityRuleInfoSource
{
    public FrozenDictionary<DomainSecurityRule.ClientSecurityRule, DomainSecurityRule> Rules { get; } =

        clientDomainModeSecurityRuleSource.GetRules()
            .ToFrozenDictionary(
                securityRule => new DomainSecurityRule.ClientSecurityRule(clientSecurityRuleNameExtractor.ExtractName(securityRule)),
                DomainSecurityRule (securityRule) => securityRule);
}
