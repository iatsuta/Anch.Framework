using Anch.SecuritySystem.SecurityRuleInfo;

namespace Anch.SecuritySystem.AvailableSecurity;

/// <summary>Lists the client rules that the current user satisfies, for example to decide which buttons a UI shows.</summary>
public interface IAvailableClientSecurityRuleSource
{
    /// <summary>Returns the client rules of the scope that the user satisfies. No domain object is involved.</summary>
    /// <param name="scope">The set of client rules to check; <see cref="ClientSecurityRuleScope.Root"/> checks all of them.</param>
    /// <exception cref="KeyNotFoundException">The scope is not registered.</exception>
    IAsyncEnumerable<DomainSecurityRule.ClientSecurityRule> GetAvailableSecurityRules(ClientSecurityRuleScope scope);
}

/// <summary>Lists the client rules that the current user satisfies for a particular domain object, for example to decide which buttons a UI shows on its card.</summary>
/// <typeparam name="TDomainObject">The type of the domain objects.</typeparam>
public interface IAvailableClientSecurityRuleSource<in TDomainObject>
{
    /// <summary>Returns the client rules of the scope that grant the user access to the object.</summary>
    /// <remarks>
    /// Every rule of the scope is checked against <paramref name="domainObject"/>, even a rule declared for another domain type.
    /// A rule that cannot be applied to <typeparamref name="TDomainObject"/> is not skipped: enumeration fails. For example,
    /// <see cref="DomainSecurityRule.CurrentUser"/> needs a relative path from the type to the user. Use a scope that contains only applicable rules.
    /// </remarks>
    /// <param name="domainObject">The object to check.</param>
    /// <param name="scope">The set of client rules to check.</param>
    /// <exception cref="KeyNotFoundException">The scope is not registered.</exception>
    IAsyncEnumerable<DomainSecurityRule.ClientSecurityRule> GetAvailableSecurityRules(TDomainObject domainObject, ClientSecurityRuleScope scope);
}