using Anch.Core;
using Anch.Core.ExpressionEvaluate;
using Anch.HierarchicalExpand;
using Anch.IdentitySource;
using Anch.SecuritySystem.Builders._Factory;
using Anch.SecuritySystem.Builders._Filter;
using Anch.SecuritySystem.ExternalSystem;

namespace Anch.SecuritySystem.Builders.QueryBuilder;

/// <summary>Builds the access filter as an expression that the database evaluates, for a domain type from its security path (factory).</summary>
public class SecurityFilterBuilderFactory<TDomainObject>(
    IServiceProxyFactory serviceProxyFactory,
    IEnumerable<IPermissionSystem> permissionSystems) :
    ISecurityFilterFactory<TDomainObject>
{
    public async Task<SecurityFilterInfo<TDomainObject>> CreateFilterAsync(DomainSecurityRule.RoleBaseSecurityRule securityRule, SecurityPath<TDomainObject> securityPath, CancellationToken ct)
    {
        var securityFilterInfoList = await permissionSystems
            .ToAsyncEnumerable()
            .Select(async (permissionSystem, lct) =>
            {
                var factoryType = typeof(SecurityFilterBuilderFactory<,>).MakeGenericType(typeof(TDomainObject), permissionSystem.PermissionType);

                var factory = serviceProxyFactory.Create<ISecurityFilterFactory<TDomainObject>>(factoryType, permissionSystem);

                return await factory.CreateFilterAsync(securityRule, securityPath, lct);
            }).ToListAsync(ct);

        return new SecurityFilterInfo<TDomainObject>(
            q => securityFilterInfoList
                 .Match(
                     () => q.Where(_ => false),
                     filter => filter.InjectFunc(q),
                     filters => filters.Aggregate(q, (state, filter) => state.Union(filter.InjectFunc(q)))),

            domainObject => securityFilterInfoList.Any(filter => filter.HasAccessFunc(domainObject)));
    }
}

/// <summary>Builds the access filter as an expression that the database evaluates, for a domain type from its security path (factory).</summary>
public class SecurityFilterBuilderFactory<TDomainObject, TPermission>(
    IIdentityInfoSource identityInfoSource,
    IExpressionEvaluatorStorage expressionEvaluatorStorage,
    IPermissionSystem<TPermission> permissionSystem,
    IHierarchicalObjectExpanderFactory hierarchicalObjectExpanderFactory) :
    FilterBuilderFactoryBase<TDomainObject, SecurityFilterBuilder<TDomainObject, TPermission>>(identityInfoSource),
    ISecurityFilterFactory<TDomainObject>
{
    private readonly IExpressionEvaluator expressionEvaluator = expressionEvaluatorStorage.GetForType(typeof(SecurityFilterBuilderFactory<TDomainObject, TPermission>));

    public async Task<SecurityFilterInfo<TDomainObject>> CreateFilterAsync(
        DomainSecurityRule.RoleBaseSecurityRule securityRule,
        SecurityPath<TDomainObject> securityPath,
        CancellationToken ct)
    {
        var securityContextRestrictions = securityRule.GetSafeSecurityContextRestrictions().ToList();

        var builder = this.CreateBuilder(securityPath, securityContextRestrictions);

        var permissionFilterExpression = builder.GetSecurityFilterExpression(securityRule.GetSafeExpandType());

        var filterExpressions =

            from permissionSource in permissionSystem.GetPermissionSources(securityRule)

            let permissionQuery = permissionSource.GetPermissionQuery()

            select ExpressionEvaluateHelper.InlineEvaluate(ee =>

                ExpressionHelper.Create((TDomainObject domainObject) =>

                    permissionQuery.Any(permission => ee.Evaluate(permissionFilterExpression, domainObject, permission))));

        var filterExpression = filterExpressions.BuildOr();

        var lazyHasAccessFunc = LazyHelper.Create(() => filterExpression.UpdateBody(CacheContainsCallVisitor.Value).Pipe(this.expressionEvaluator.Compile));

        return new SecurityFilterInfo<TDomainObject>(
            q => q.Where(filterExpression),
            v => lazyHasAccessFunc.Value(v));
    }

    protected override SecurityFilterBuilder<TDomainObject, TPermission> CreateBuilder(
        SecurityPath<TDomainObject>.ConditionPath securityPath)
    {
        return new ConditionFilterBuilder<TDomainObject, TPermission>(securityPath);
    }

    protected override SecurityFilterBuilder<TDomainObject, TPermission> CreateBuilder<TSecurityContext, TSecurityContextIdent>(
        SecurityPath<TDomainObject>.SingleSecurityPath<TSecurityContext> securityPath,
        SecurityContextRestriction<TSecurityContext>? securityContextRestriction,
        IIdentityInfo<TSecurityContext, TSecurityContextIdent> identityInfo)
    {
        return new SingleContextFilterBuilder<TDomainObject, TPermission, TSecurityContext, TSecurityContextIdent>(
            permissionSystem, hierarchicalObjectExpanderFactory, securityPath, securityContextRestriction, identityInfo);
    }

    protected override SecurityFilterBuilder<TDomainObject, TPermission> CreateBuilder<TSecurityContext, TSecurityContextIdent>(
        SecurityPath<TDomainObject>.ManySecurityPath<TSecurityContext> securityPath,
        SecurityContextRestriction<TSecurityContext>? securityContextRestriction,
        IIdentityInfo<TSecurityContext, TSecurityContextIdent> identityInfo)
    {
        return new ManyContextFilterBuilder<TDomainObject, TPermission, TSecurityContext, TSecurityContextIdent>(
            permissionSystem, hierarchicalObjectExpanderFactory, securityPath, securityContextRestriction, identityInfo);
    }

    protected override SecurityFilterBuilder<TDomainObject, TPermission> CreateBuilder(
        SecurityPath<TDomainObject>.OrSecurityPath securityPath,
        IReadOnlyList<SecurityContextRestriction> securityContextRestrictions)
    {
        return new OrFilterBuilder<TDomainObject, TPermission>(this, securityPath, securityContextRestrictions);
    }

    protected override SecurityFilterBuilder<TDomainObject, TPermission> CreateBuilder(
        SecurityPath<TDomainObject>.AndSecurityPath securityPath,
        IReadOnlyList<SecurityContextRestriction> securityContextRestrictions)
    {
        return new AndFilterBuilder<TDomainObject, TPermission>(this, securityPath, securityContextRestrictions);
    }

    protected override SecurityFilterBuilder<TDomainObject, TPermission> CreateBuilder<TNestedObject>(
        SecurityPath<TDomainObject>.NestedManySecurityPath<TNestedObject> securityPath,
        IReadOnlyList<SecurityContextRestriction> securityContextRestrictions)
    {
        var nestedBuilderFactory = new SecurityFilterBuilderFactory<TNestedObject, TPermission>(
            identityInfoSource,
            expressionEvaluatorStorage,
            permissionSystem,
            hierarchicalObjectExpanderFactory);

        return new NestedManyFilterBuilder<TDomainObject, TPermission, TNestedObject>(
            nestedBuilderFactory,
            securityPath,
            securityContextRestrictions);
    }
}