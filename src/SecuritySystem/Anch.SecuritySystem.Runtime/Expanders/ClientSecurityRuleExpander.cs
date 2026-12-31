using Anch.SecuritySystem.SecurityRuleInfo;

namespace Anch.SecuritySystem.Expanders;

/// <summary>Replaces a client rule with the rule registered under its name.</summary>
public class ClientSecurityRuleExpander(IClientSecurityRuleInfoSource clientSecurityRuleInfoSource) : IClientSecurityRuleExpander
{
    public DomainSecurityRule Expand(DomainSecurityRule.ClientSecurityRule baseSecurityRule)
    {
        return baseSecurityRule.WithDefaultCredential(securityRule =>
            clientSecurityRuleInfoSource.Rules.GetValueOrDefault(securityRule) ?? throw new ArgumentOutOfRangeException(nameof(securityRule),
                $"{nameof(DomainSecurityRule.ClientSecurityRule)} with name \"{securityRule.Name}\" not found"));
    }
}