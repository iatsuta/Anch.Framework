using Anch.SecuritySystem.DomainServices;
using Anch.SecuritySystem.SecurityRuleInfo;

namespace Anch.SecuritySystem.AvailableSecurity;

/// <summary>Creates a client rule source whose rules are checked with the security system of the given user.</summary>
public class AvailableClientSecurityRuleSourceFactory(
    IClientSecurityRuleScopeExpander clientSecurityRuleScopeExpander,
    ISecuritySystemFactory securitySystemFactory) : IAvailableClientSecurityRuleSourceFactory
{
    public IAvailableClientSecurityRuleSource Create(SecurityRuleCredential securityRuleCredential)
    {
        return new AvailableClientSecurityRuleSource(clientSecurityRuleScopeExpander, securitySystemFactory.Create(securityRuleCredential));
    }
}

/// <summary>Creates a client rule source whose rules are checked against domain objects with the permissions of the given user.</summary>
public class AvailableClientSecurityRuleSourceFactory<TDomainObject>(
    IClientSecurityRuleScopeExpander clientSecurityRuleScopeExpander,
    IDomainSecurityService<TDomainObject> domainSecurityService) : IAvailableClientSecurityRuleSourceFactory<TDomainObject>
{
    public IAvailableClientSecurityRuleSource<TDomainObject> Create(SecurityRuleCredential securityRuleCredential)
    {
        return new AvailableClientSecurityRuleSource<TDomainObject>(clientSecurityRuleScopeExpander, domainSecurityService, securityRuleCredential);
    }
}