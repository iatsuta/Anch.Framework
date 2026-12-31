using System.Collections.Frozen;

namespace Anch.SecuritySystem.SecurityRuleInfo;

/// <summary>Supplies the registered client rules.</summary>
public interface IClientSecurityRuleInfoSource
{
    /// <summary>Key under which the individual sources that make up the composite are registered.</summary>
    public const string ElementKey = "Element";

    /// <summary>The client rules and the implementations they stand for.</summary>
    FrozenDictionary<DomainSecurityRule.ClientSecurityRule, DomainSecurityRule> Rules { get; }
}
