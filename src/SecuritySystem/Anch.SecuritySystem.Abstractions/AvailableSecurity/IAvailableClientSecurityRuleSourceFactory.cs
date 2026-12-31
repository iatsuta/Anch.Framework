namespace Anch.SecuritySystem.AvailableSecurity;

/// <summary>Creates sources of available client rules for a given user.</summary>
public interface IAvailableClientSecurityRuleSourceFactory
{
    /// <summary>Creates a source of available client rules for the given user.</summary>
    IAvailableClientSecurityRuleSource Create(SecurityRuleCredential securityRuleCredential);
}

/// <summary>Creates an <see cref="IAvailableClientSecurityRuleSource{TDomainObject}"/> for a given user instead of the current one.</summary>
/// <typeparam name="TDomainObject">The type of the domain objects.</typeparam>
public interface IAvailableClientSecurityRuleSourceFactory<in TDomainObject>
{
    /// <summary>Creates a source of client rules available to the given user for a domain object.</summary>
    /// <param name="securityRuleCredential">Whose permissions are checked. A rule that already has its own credential keeps it.</param>
    IAvailableClientSecurityRuleSource<TDomainObject> Create(SecurityRuleCredential securityRuleCredential);
}