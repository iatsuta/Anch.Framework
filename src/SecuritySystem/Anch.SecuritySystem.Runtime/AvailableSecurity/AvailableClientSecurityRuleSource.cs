using Anch.SecuritySystem.DomainServices;
using Anch.SecuritySystem.SecurityRuleInfo;

namespace Anch.SecuritySystem.AvailableSecurity;

/// <summary>Lists the client rules that pass the check of the given security system.</summary>
public class AvailableClientSecurityRuleSource(
    IClientSecurityRuleScopeExpander clientSecurityRuleScopeExpander,
    ISecuritySystem securitySystem) : IAvailableClientSecurityRuleSource
{
    public IAsyncEnumerable<DomainSecurityRule.ClientSecurityRule> GetAvailableSecurityRules(ClientSecurityRuleScope scope) =>

        clientSecurityRuleScopeExpander.Expand(scope)
            .ToAsyncEnumerable()
            .Where(async (pair, ct) => await securitySystem.HasAccessAsync(pair.Value, ct))
            .Select(pair => pair.Key);
}

/// <summary>Lists the client rules that grant the given user access to a domain object.</summary>
public class AvailableClientSecurityRuleSource<TDomainObject>(
    IClientSecurityRuleScopeExpander clientSecurityRuleScopeExpander,
    IDomainSecurityService<TDomainObject> domainSecurityService,
    SecurityRuleCredential securityRuleCredential) : IAvailableClientSecurityRuleSource<TDomainObject>
{
    public IAsyncEnumerable<DomainSecurityRule.ClientSecurityRule> GetAvailableSecurityRules(TDomainObject domainObject, ClientSecurityRuleScope scope) =>

        clientSecurityRuleScopeExpander.Expand(scope)
            .ToAsyncEnumerable()
            .Where(async (pair, ct) => await domainSecurityService.GetSecurityProvider(pair.Value.TryApply(securityRuleCredential))
                .HasAccessAsync(domainObject, ct))
            .Select(pair => pair.Key);
}