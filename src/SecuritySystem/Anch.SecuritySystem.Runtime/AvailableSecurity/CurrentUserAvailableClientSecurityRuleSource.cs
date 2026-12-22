using Anch.SecuritySystem.SecurityRuleInfo;

namespace Anch.SecuritySystem.AvailableSecurity;

/// <summary>Lists the client rules available for a domain object with the default credential of the scope (normally the current user).</summary>
public class CurrentUserAvailableClientSecurityRuleSource<TDomainObject>(
    IAvailableClientSecurityRuleSourceFactory<TDomainObject> availableClientSecurityRuleSourceFactory,
    SecurityRuleCredential securityRuleCredential) : IAvailableClientSecurityRuleSource<TDomainObject>
{
    private readonly IAvailableClientSecurityRuleSource<TDomainObject> innerSource = availableClientSecurityRuleSourceFactory.Create(securityRuleCredential);

    public IAsyncEnumerable<DomainSecurityRule.ClientSecurityRule> GetAvailableSecurityRules(TDomainObject domainObject, ClientSecurityRuleScope scope) =>
        this.innerSource.GetAvailableSecurityRules(domainObject, scope);
}