using System.Collections.Frozen;

namespace Anch.SecuritySystem.SecurityRuleInfo;

/// <summary>Builds scopes from the client rules supplied by <see cref="IClientSecurityRuleInfoSource"/>.</summary>
public class ClientSecurityRuleScopeFactory(
    IClientSecurityRuleInfoSource clientSecurityRuleInfoSource) : IClientSecurityRuleScopeFactory
{
    public ClientSecurityRuleScopeInfo Create(ClientSecurityRuleScope scope, DomainSecurityRule[] rules) =>

        new(scope, rules.Select(this.Resolve).Distinct().ToFrozenDictionary(pair => pair.Key, pair => pair.Value));

    /// <summary>
    /// Finds the registered client rule: a <see cref="DomainSecurityRule.ClientSecurityRule"/> is matched by name, any other rule by implementation.
    /// </summary>
    /// <param name="rule">The rule to find.</param>
    /// <exception cref="InvalidOperationException">No client rule matches, or several share the implementation. In the latter case pass the rule name instead.</exception>
    /// <returns>The client rule and the implementation it stands for.</returns>
    private KeyValuePair<DomainSecurityRule.ClientSecurityRule, DomainSecurityRule> Resolve(DomainSecurityRule rule)
    {
        var rules = clientSecurityRuleInfoSource.Rules;

        if (rule is DomainSecurityRule.ClientSecurityRule clientSecurityRule)
        {
            return rules.TryGetValue(clientSecurityRule, out var implementation)
                ? KeyValuePair.Create(clientSecurityRule, implementation)
                : throw new InvalidOperationException($"No client security rule found for {rule}");
        }

        var matches = rules.Where(pair => pair.Value == rule).ToArray();

        return matches switch
        {
            [var match] => match,

            [] => throw new InvalidOperationException($"No client security rule found for {rule}"),

            _ => throw new InvalidOperationException(
                $"Can't determine the client security rule by the implementation '{rule}': it is shared by {string.Join(", ", matches.Select(match => $"'{match.Key.Name}'"))}. "
                + $"Pass the rule name explicitly: new {nameof(DomainSecurityRule)}.{nameof(DomainSecurityRule.ClientSecurityRule)}(name)")
        };
    }
}