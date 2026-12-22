using System.Collections.Frozen;
using System.Reflection;

namespace Anch.SecuritySystem.SecurityRuleInfo;

/// <summary>Collects the client rules declared as static properties of a type.</summary>
public class SourceTypeClientSecurityRuleInfoSource(IClientSecurityRuleNameExtractor clientSecurityRuleNameExtractor, Type sourceType) : IClientSecurityRuleInfoSource
{
    public FrozenDictionary<DomainSecurityRule.ClientSecurityRule, DomainSecurityRule> Rules { get; } =

        sourceType.GetProperties(BindingFlags.Static | BindingFlags.Public)
                  .Where(prop => typeof(DomainSecurityRule).IsAssignableFrom(prop.PropertyType))
                  .ToFrozenDictionary(
                      prop => new DomainSecurityRule.ClientSecurityRule(clientSecurityRuleNameExtractor.ExtractName(prop)),
                      prop => (DomainSecurityRule)prop.GetValue(null)!);
}