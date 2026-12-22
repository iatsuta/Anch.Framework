using Anch.Core;
using Anch.Core.Auth;
using Anch.Core.ExpressionEvaluate;
using Anch.DependencyInjection;
using Anch.GenericRepository;
using Anch.HierarchicalExpand.DependencyInjection;
using Anch.IdentitySource.DependencyInjection;
using Anch.RelativePath;
using Anch.SecuritySystem.AccessDenied;
using Anch.SecuritySystem.AvailableSecurity;
using Anch.SecuritySystem.Builders._Factory;
using Anch.SecuritySystem.Builders.AccessorsBuilder;
using Anch.SecuritySystem.Builders.MaterializedBuilder;
using Anch.SecuritySystem.DependencyInjection.Domain;
using Anch.SecuritySystem.DomainServices;
using Anch.SecuritySystem.Expanders;
using Anch.SecuritySystem.ExternalSystem;
using Anch.SecuritySystem.ExternalSystem.ApplicationSecurity;
using Anch.SecuritySystem.ExternalSystem.Management;
using Anch.SecuritySystem.ExternalSystem.SecurityContextStorage;
using Anch.SecuritySystem.PermissionOptimization;
using Anch.SecuritySystem.Providers;
using Anch.SecuritySystem.SecurityAccessor;
using Anch.SecuritySystem.SecurityRuleInfo;
using Anch.SecuritySystem.Services;
using Anch.SecuritySystem.UserSource;
using Anch.VisualIdentitySource.DependencyInjection;

using Microsoft.Extensions.DependencyInjection;

namespace Anch.SecuritySystem.DependencyInjection;

/// <summary>Collects the settings of the security system and turns them into registrations.</summary>
public class SecuritySystemSetup : ISecuritySystemSetup, IServiceInitializer
{
    private readonly List<DomainSecurityServiceSetup> domainBuilders = [];

    private readonly HashSet<Type> userSourceTypes = [];

    private DomainSecurityRule.RoleBaseSecurityRule securityAdministratorRule = SecurityRole.Administrator;

    private readonly List<Action<IServiceCollection>> registerActions = [];

    private Action<IServiceCollection>? registerRunAsManagerAction;

    private Action<IServiceCollection>? registerQueryableSourceAction;

    private Action<IServiceCollection> registerRawCurrentUserAction = sc => sc.AddKeyedScoped<ICurrentUser, RawCurrentUser>(ICurrentUser.RawKey);

    private Action<IServiceCollection> registerDefaultCurrentUserAction =
        sc => sc.AddKeyedSingleton<ICurrentUser>(ICurrentUser.DefaultKey,
            (_, __) => FixedCurrentUser.CurrentMachine); // TODO: remove factory after fix https://github.com/dotnet/runtime/issues/126960

    private Action<IServiceCollection>? registerGenericRepositoryAction;

    private SecurityRuleCredential defaultSecurityRuleCredential = new SecurityRuleCredential.CurrentUserWithRunAsCredential();

    private Type accessDeniedExceptionServiceType = typeof(AccessDeniedExceptionService);

    private Type clientDomainModeSecurityRuleSource = typeof(ClientDomainModeSecurityRuleSource);

    private Type securityAccessorInfinityStorageType = typeof(FakeSecurityAccessorInfinityStorage);


    private readonly List<Action<IHierarchicalExpandSetup>> hierarchicalSetupActions = [];

    private readonly List<Action<IIdentitySourceSetup>> identitySetupActions = [];

    private readonly List<Action<IVisualIdentitySourceSetup>> visualIdentitySetupActions = [];


    public bool InitializeDefaultRoles { get; set; } = true;

    public bool AutoAddSelfRelativePath { get; set; } = true;

    public ISecuritySystemSetup SetSecurityAdministratorRule(DomainSecurityRule.RoleBaseSecurityRule rule)
    {
        this.securityAdministratorRule = rule;

        return this;
    }

    public ISecuritySystemSetup AddSecurityContext<TSecurityContext>(TypedSecurityIdentity identity,
        Action<ISecurityContextInfoSetup<TSecurityContext>>? setup = null)
        where TSecurityContext : class, ISecurityContext
    {
        var builder = new SecurityContextInfoSetup<TSecurityContext>(identity);

        setup?.Invoke(builder);

        if (builder.IdentitySetupAction is not null)
        {
            this.identitySetupActions.Add(builder.IdentitySetupAction);
        }

        if (builder.VisualIdentitySetupAction is not null)
        {
            this.visualIdentitySetupActions.Add(builder.VisualIdentitySetupAction);
        }

        if (builder.HierarchicalSetupAction is not null)
        {
            this.hierarchicalSetupActions.Add(builder.HierarchicalSetupAction);
        }

        this.registerActions.Add(sc => builder.Register(sc));

        return this;
    }

    public ISecuritySystemSetup AddDomainSecurity<TDomainObject>(Action<IDomainSecurityServiceSetup<TDomainObject>> setup)
    {
        var builder = new DomainSecurityServiceSetup<TDomainObject>();

        setup(builder);

        this.domainBuilders.Add(builder);

        return this;
    }

    public ISecuritySystemSetup AddSecurityRole(SecurityRole securityRole, SecurityRoleInfo info)
    {
        this.registerActions.Add(sc => this.AddSecurityRole(sc, new FullSecurityRole(securityRole.Name, info)));

        return this;
    }

    public ISecuritySystemSetup AddSecurityRule(DomainSecurityRule.SecurityRuleHeader header, DomainSecurityRule implementation)
    {
        this.registerActions.Add(sc => sc.AddSingleton(new SecurityRuleHeaderInfo(header, implementation)));

        return this;
    }

    public ISecuritySystemSetup AddSecurityOperation(SecurityOperation securityOperation, SecurityOperationInfo info)
    {
        this.registerActions.Add(sc => sc.AddSingleton(new FullSecurityOperation(securityOperation, info)));

        return this;
    }

    public ISecuritySystemSetup AddPermissionSystem<TPermissionSystemFactory>()
        where TPermissionSystemFactory : class, IPermissionSystemFactory
    {
        this.registerActions.Add(sc => sc.AddScoped<IPermissionSystemFactory, TPermissionSystemFactory>());

        return this;
    }

    public ISecuritySystemSetup AddPermissionSystem(Func<IServiceProvider, IPermissionSystemFactory> getFactory)
    {
        this.registerActions.Add(sc => sc.AddScopedFrom(getFactory));

        return this;
    }

    public ISecuritySystemSetup AddPermissionSystem(Func<IServiceProxyFactory, IPermissionSystemFactory> getFactory)
    {
        this.registerActions.Add(sc => sc.AddScopedFrom(getFactory));

        return this;
    }

    public ISecuritySystemSetup AddRunAsValidator<TValidator>()
        where TValidator : class, IRunAsValidator
    {
        this.registerActions.Add(sc => sc.AddScoped<TValidator>());

        return this;
    }

    public ISecuritySystemSetup AddExtensions(ISecuritySystemExtension extensions)
    {
        this.registerActions.Add(extensions.AddServices);

        return this;
    }

    public ISecuritySystemSetup SetAccessDeniedExceptionService<TAccessDeniedExceptionService>()
        where TAccessDeniedExceptionService : class, IAccessDeniedExceptionService
    {
        this.accessDeniedExceptionServiceType = typeof(TAccessDeniedExceptionService);

        return this;
    }

    public ISecuritySystemSetup AddUserSource<TUser>(Action<IUserSourceSetup<TUser>>? setupUserSource)
        where TUser : class
    {
        if (!this.userSourceTypes.Add(typeof(TUser)))
        {
            throw new InvalidOperationException($"{nameof(UserSource<>)} for {typeof(TUser).Name} already initialized");
        }

        var userSourceBuilder = new UserSourceSetup<TUser>();

        setupUserSource?.Invoke(userSourceBuilder);

        if (userSourceBuilder.VisualIdentitySetupAction is not null)
        {
            this.visualIdentitySetupActions.Add(userSourceBuilder.VisualIdentitySetupAction);
        }

        this.registerActions.Add(sc =>
        {
            var info = new UserSourceInfo<TUser>(userSourceBuilder.FilterPath);

            sc.AddSingleton<UserSourceInfo>(info);
            sc.AddSingleton(info);

            sc.AddScopedFrom<IUserSource, IUserSource<TUser>>();

            sc.AddScoped(typeof(IMissedUserService<TUser>), userSourceBuilder.MissedUserServiceType);
        });

        if (userSourceBuilder.RunAsPath is not null)
        {
            if (this.registerRunAsManagerAction is null)
            {
                this.registerRunAsManagerAction = sc =>
                {
                    sc.AddSingleton(new UserSourceRunAsInfo<TUser>(userSourceBuilder.RunAsPath));
                    sc.AddScoped<IRunAsManager, RunAsManager<TUser>>();
                };
            }
            else
            {
                throw new InvalidOperationException("RunAs already initialized");
            }
        }

        return this;
    }

    public ISecuritySystemSetup SetSecurityAccessorInfinityStorage<TStorage>()
        where TStorage : class, ISecurityAccessorInfinityStorage
    {
        this.securityAccessorInfinityStorageType = typeof(TStorage);

        return this;
    }

    public ISecuritySystemSetup AddPrincipalManagementListener<TPrincipalManagementListener>()
        where TPrincipalManagementListener : class, IPrincipalManagementListener
    {
        this.registerActions.Add(sc => sc.AddScoped<IPrincipalManagementListener, TPrincipalManagementListener>());

        return this;
    }

    public ISecuritySystemSetup AddPrincipalManagementService<TPrincipalManagementService>()
        where TPrincipalManagementService : class, IPrincipalManagementService
    {
        this.registerActions.Add(sc => sc.AddKeyedScoped<IPrincipalManagementService, TPrincipalManagementService>(IPrincipalManagementService.ElementKey));

        return this;
    }

    public ISecuritySystemSetup SetDefaultSecurityRuleCredential(SecurityRuleCredential securityRuleCredential)
    {
        this.defaultSecurityRuleCredential = securityRuleCredential;

        return this;
    }

    public ISecuritySystemSetup SetClientDomainModeSecurityRuleSource<TClientDomainModeSecurityRuleSource>()
        where TClientDomainModeSecurityRuleSource : class, IClientDomainModeSecurityRuleSource
    {
        this.clientDomainModeSecurityRuleSource = typeof(TClientDomainModeSecurityRuleSource);

        return this;
    }

    public ISecuritySystemSetup AddClientSecurityRuleInfoSource<TClientSecurityRuleInfoSource>()
        where TClientSecurityRuleInfoSource : class, IClientSecurityRuleInfoSource
    {
        this.registerActions.Add(sc =>
            sc.AddKeyedSingleton<IClientSecurityRuleInfoSource, TClientSecurityRuleInfoSource>(IClientSecurityRuleInfoSource.ElementKey));

        return this;
    }

    public ISecuritySystemSetup AddClientSecurityRuleScope(ClientSecurityRuleScope scope, params DomainSecurityRule[] rules)
    {
        this.registerActions.Add(sc => sc.AddSingletonFrom((IClientSecurityRuleScopeFactory factory) => factory.Create(scope, rules)));

        return this;
    }

    public ISecuritySystemSetup AddClientSecurityRuleInfoSource(Type sourceType)
    {
        this.registerActions.Add(sc => sc.AddKeyedSingleton<IClientSecurityRuleInfoSource>(IClientSecurityRuleInfoSource.ElementKey,
            (sp, _) => sp.GetRequiredService<IServiceProxyFactory>()
                .Create<IClientSecurityRuleInfoSource, SourceTypeClientSecurityRuleInfoSource>(sourceType)));

        return this;
    }

    public ISecuritySystemSetup SetQueryableSource<TQueryableSource>()
        where TQueryableSource : class, IQueryableSource
    {
        this.registerQueryableSourceAction = sc => sc.AddScoped<IQueryableSource, TQueryableSource>();

        return this;
    }

    public ISecuritySystemSetup SetQueryableSource(Func<IServiceProvider, IQueryableSource> getQueryableSource)
    {
        this.registerQueryableSourceAction = sc => sc.AddScoped(getQueryableSource);

        return this;
    }

    public ISecuritySystemSetup SetRawCurrentUser<TCurrentUser>()
        where TCurrentUser : class, ICurrentUser
    {
        this.registerRawCurrentUserAction = sc => sc.AddKeyedScoped<ICurrentUser, TCurrentUser>(ICurrentUser.RawKey);

        return this;
    }

    public ISecuritySystemSetup SetDefaultCurrentUser<TDefaultCurrentUser>()
        where TDefaultCurrentUser : class, ICurrentUser
    {
        this.registerDefaultCurrentUserAction = sc => sc.AddKeyedSingleton<ICurrentUser, TDefaultCurrentUser>(ICurrentUser.DefaultKey);

        return this;
    }

    public ISecuritySystemSetup SetDefaultCancellationTokenSource<TDefaultCancellationTokenSource>()
        where TDefaultCancellationTokenSource : class, IDefaultCancellationTokenSource
    {
        this.registerActions.Add(sc => sc.ReplaceSingleton<IDefaultCancellationTokenSource, TDefaultCancellationTokenSource>());

        return this;
    }

    public ISecuritySystemSetup SetGenericRepository<TGenericRepository>()
        where TGenericRepository : class, IGenericRepository
    {
        this.registerGenericRepositoryAction = sc => sc.AddScoped<IGenericRepository, TGenericRepository>();

        return this;
    }

    private void AddSecurityRole(IServiceCollection services, FullSecurityRole fullSecurityRole)
    {
        if (this.InitializeDefaultRoles)
        {
            services.AddSingleton(new PreInitializerFullSecurityRole(fullSecurityRole));
        }
        else
        {
            services.AddSingleton(fullSecurityRole);
        }
    }

    public void Initialize(IServiceCollection services)
    {
        this.RegisterGeneralServices(services);

        services.AddIdentitySource(s => this.identitySetupActions.Foreach(action => action(s)));
        services.AddVisualIdentitySource(s => this.visualIdentitySetupActions.ForEach(action => action(s)));
        services.AddHierarchicalExpand(s => this.hierarchicalSetupActions.ForEach(action => action(s)));

        (this.registerQueryableSourceAction ?? throw new InvalidOperationException("QueryableSource must be initialized")).Invoke(services);

        (this.registerGenericRepositoryAction ?? throw new InvalidOperationException("GenericRepository must be initialized")).Invoke(services);

        this.registerRawCurrentUserAction.Invoke(services);
        this.registerDefaultCurrentUserAction.Invoke(services);

        services.AddSingleton(new SecurityAdministratorRuleInfo(this.securityAdministratorRule));

        this.registerActions.ForEach(v => v(services));

        if (this.registerRunAsManagerAction is not null)
        {
            this.registerRunAsManagerAction(services);
        }

        if (this.InitializeDefaultRoles)
        {
            services.AddSingleton<IInitializedSecurityRoleSource, InitializedSecurityRoleSource>();
            services.AddSingletonFrom((IInitializedSecurityRoleSource source) => source.GetSecurityRoles());
        }

        services.AddSingleton(typeof(IAccessDeniedExceptionService), this.accessDeniedExceptionServiceType);

        services.AddScoped(typeof(ISecurityAccessorInfinityStorage), this.securityAccessorInfinityStorageType);

        services.AddSingleton(this.defaultSecurityRuleCredential);

        services.AddSingleton(typeof(IClientDomainModeSecurityRuleSource), this.clientDomainModeSecurityRuleSource);

        foreach (var domainBuilder in this.domainBuilders)
        {
            domainBuilder.Initialize(services);

            if (this.AutoAddSelfRelativePath)
            {
                services.AddSingleton(
                    typeof(IRelativeDomainPathInfo<,>).MakeGenericType(domainBuilder.DomainType, domainBuilder.DomainType),
                    typeof(SelfRelativeDomainPathInfo<>).MakeGenericType(domainBuilder.DomainType));
            }
        }
    }

    private IServiceCollection RegisterGeneralServices(IServiceCollection services)
    {
        return services

            .AddScoped<ImpersonateState>()
            .AddScopedFrom<IImpersonateState, ImpersonateState>()
            .AddScoped<IImpersonateService, ImpersonateService>()

            .AddScoped(typeof(IPermissionLoader<,>), typeof(PermissionLoader<,>))

            .AddScoped<IUserNameResolver, UserNameResolver>()
            .AddScoped<ISyncUserNameResolver, SyncUserNameResolver>()

            .AddScoped<IRawPrincipalManagementListener, RootPrincipalManagementListener>()
            .AddScoped<IPrincipalManagementService, RootPrincipalManagementService>()

            .AddSingleton(typeof(IManagedPrincipalHeaderConverterFactory<>), typeof(ManagedPrincipalHeaderConverterFactory<>))
            .AddSingleton(typeof(IManagedPrincipalHeaderConverter<>), typeof(ManagedPrincipalHeaderConverter<>))
            .AddScoped(typeof(IPrincipalDomainService<>), typeof(PrincipalDomainService<>))
            .AddScoped(typeof(IAvailablePermissionFilterFactory<>), typeof(AvailablePermissionFilterFactory<>))
            .AddScoped(typeof(IAvailablePermissionSource<>), typeof(AvailablePermissionSource<>))
            .AddSingleton<IPermissionBindingInfoSource, PermissionBindingInfoSource>()

            .AddSingleton(typeof(ISecurityIdentityManager<>), typeof(SecurityIdentityManager<>))
            .AddSingleton(typeof(ISecurityIdentityConverter<>), typeof(SecurityIdentityConverter<>))
            .AddSingleton<IPrincipalDataSecurityIdentityManager, PrincipalDataSecurityIdentityManager>()

            .AddSingleton<IMissedUserErrorSource, MissedUserErrorSource>()

            .AddSingleton(typeof(IIdentsParser<>), typeof(IdentsParser<>))
            .AddSingleton<IDomainObjectIdentsParser, DomainObjectIdentsParser>()

            .AddScoped(typeof(ISecurityRepository<>), typeof(SecurityRepository<>))
            .AddSingleton(typeof(ISecurityIdentityFilterFactory<>), typeof(SecurityIdentityFilterFactory<>))

            .AddSingleton<IExpressionEvaluatorStorage>(_ => new ExpressionEvaluatorStorage(LambdaCompileMode.All))

            .AddSingleton(typeof(IDefaultUserConverter<>), typeof(DefaultUserConverter<>))
            .AddScoped(typeof(ICurrentUserSource<>), typeof(CurrentUserSource<>))
            .AddScoped(typeof(IUserSource<>), typeof(UserSource<>))
            .AddScoped(typeof(IUserQueryableSource<>), typeof(UserQueryableSource<>))
            .AddScoped(typeof(IUserNameResolver<>), typeof(UserNameResolver<>))
            .AddScoped(typeof(IUserFilterFactory<>), typeof(UserFilterFactory<>))
            .AddKeyedScoped(typeof(ICurrentUserSource<>), nameof(SecurityRuleCredential.CurrentUserWithoutRunAsCredential),
                typeof(WithoutRunAsCurrentUserSource<>))
            .AddSingleton<SecurityAdministratorRuleFactory>()

            .AddSingleton(typeof(IUserCredentialMatcher<>), typeof(UserCredentialMatcher<>))

            .AddScoped<ISecurityContextStorage, SecurityContextStorage>()
            .AddScoped(typeof(LocalStorage<,>))

            .AddScoped<IRootPrincipalSourceService, RootPrincipalSourceService>()

            .AddSingleton<IClientSecurityRuleNameExtractor, ClientSecurityRuleNameExtractor>()
            .AddSingleton<IClientSecurityRuleInfoSource, RootClientSecurityRuleInfoSource>()
            .AddKeyedSingleton<IClientSecurityRuleInfoSource, DomainModeClientSecurityRuleInfoSource>(IClientSecurityRuleInfoSource.ElementKey)

            .AddSingleton<IExpandedRoleGroupSecurityRuleSetOptimizer, ExpandedRoleGroupSecurityRuleSetOptimizer>()

            .AddSingleton<ISecurityRuleHeaderExpander, SecurityRuleHeaderExpander>()
            .AddSingleton<IClientSecurityRuleExpander, ClientSecurityRuleExpander>()
            .AddSingleton<ISecurityModeExpander, SecurityModeExpander>()
            .AddSingleton<ISecurityOperationExpander, SecurityOperationExpander>()
            .AddSingleton<ISecurityRoleGroupExpander, SecurityRoleGroupExpander>()
            .AddSingleton<IRoleFactorySecurityRuleExpander, RoleFactorySecurityRuleExpander>()
            .AddSingleton<ISecurityRuleExpander, RootSecurityRuleExpander>()
            .AddSingleton<ISecurityRoleSource, SecurityRoleSource>()
            .AddSingleton<ISecurityOperationInfoSource, SecurityOperationInfoSource>()
            .AddScoped<ISecurityContextSource, SecurityContextSource>()
            .AddSingleton<ISecurityContextInfoSource, SecurityContextInfoSource>()

            .AddKeyedSingleton<ISecurityRuleOptimizer, SecurityRuleBasicOptimizer>(ISecurityRuleOptimizer.BasicKey)
            .AddKeyedSingleton<ISecurityRuleOptimizer, SecurityRuleAccessOptimizer>(ISecurityRuleOptimizer.AccessKey)
            .AddKeyedSingleton<ISecurityRuleOptimizer, SecurityRuleDeepOptimizer>(ISecurityRuleOptimizer.DeepKey)

            .AddScoped(typeof(IRoleBaseSecurityProviderFactory<>), typeof(RoleBaseSecurityProviderFactory<>))
            .AddScoped(typeof(IDomainSecurityProviderFactory<>), typeof(DomainSecurityProviderFactory<>))
            .AddSingleton<ISecurityPathRestrictionService, SecurityPathRestrictionService>()
            .AddScoped(typeof(ISecurityFilterFactory<>), typeof(SecurityFilterBuilderFactory<>))
            .AddScoped(typeof(IAccessorsFilterFactory<>), typeof(AccessorsFilterBuilderFactory<>))
            .AddScoped<ICurrentUser, CurrentUser>()
            .AddKeyedScoped<ICurrentUser, ImpersonatedCurrentUser>(ICurrentUser.ImpersonatedKey)
            .AddKeyedScoped(
                typeof(ISecurityProvider<>),
                nameof(DomainSecurityRule.CurrentUser),
                typeof(CurrentUserSecurityProvider<>))
            .AddKeyedSingleton(
                typeof(ISecurityProvider<>),
                nameof(DomainSecurityRule.AccessDenied),
                typeof(AccessDeniedSecurityProvider<>))
            .AddKeyedSingleton(typeof(ISecurityProvider<>), nameof(SecurityRule.Disabled), typeof(DisabledSecurityProvider<>))

            .AddSingleton(typeof(ISecurityProvider<>), typeof(DisabledSecurityProvider<>))

            .AddKeyedSingleton(typeof(ISecurityProvider<>), nameof(SecurityRule.View), typeof(ViewSecurityProvider<>))
            .AddKeyedSingleton(typeof(ISecurityProvider<>), nameof(SecurityRule.Edit), typeof(EditSecurityProvider<>))
            .AddScoped(typeof(IDomainSecurityService<>), typeof(DomainSecurityService<>))

            .AddScoped<ISecuritySystemFactory, SecuritySystemFactory>()
            .AddScoped(sp =>
            {
                var factory = sp.GetRequiredService<ISecuritySystemFactory>();
                var securityRuleCredential = sp.GetRequiredService<SecurityRuleCredential>();

                return factory.Create(securityRuleCredential);
            })

            .AddKeyedScoped(
                nameof(SecurityRuleCredential.CurrentUserWithoutRunAsCredential),
                (sp, _) => sp.GetRequiredService<ISecuritySystemFactory>()
                    .Create(new SecurityRuleCredential.CurrentUserWithoutRunAsCredential()))

            .AddScoped(sp =>
            {
                var factoryList = sp.GetServices<IPermissionSystemFactory>();
                var securityRuleCredential = sp.GetRequiredService<SecurityRuleCredential>();

                return factoryList.Select(factory => factory.Create(securityRuleCredential));
            })

            .AddSingleton<ISecurityRoleResolver, SecurityRoleResolver>()
            .AddSingleton<ISecurityRoleIdentsResolver, SecurityRoleIdentsResolver>()

            .AddSingleton<IRuntimePermissionOptimizationService, RuntimePermissionOptimizationService>()

            .AddSingleton<ISecurityAccessorDataOptimizer, SecurityAccessorDataOptimizer>()
            .AddKeyedScoped<ISecurityAccessorResolver, RawSecurityAccessorResolver>(ISecurityAccessorResolver.RawKey)
            .AddScoped<ISecurityAccessorResolver, RootSecurityAccessorResolver>()

            .AddScoped(sp =>
            {
                var factory = sp.GetRequiredService<IAvailableSecurityRoleSourceFactory>();
                var securityRuleCredential = sp.GetRequiredService<SecurityRuleCredential>();

                return factory.Create(securityRuleCredential);
            })
            .AddScoped<IAvailableSecurityRoleSourceFactory, AvailableSecurityRoleSourceFactory>()
            .AddScoped<IAvailableSecurityOperationSource, AvailableSecurityOperationSource>()
            .AddScoped(sp =>
            {
                var factory = sp.GetRequiredService<IAvailableClientSecurityRuleSourceFactory>();
                var securityRuleCredential = sp.GetRequiredService<SecurityRuleCredential>();

                return factory.Create(securityRuleCredential);
            })
            .AddScoped<IAvailableClientSecurityRuleSourceFactory, AvailableClientSecurityRuleSourceFactory>()

            .AddScoped(typeof(IAvailableClientSecurityRuleSource<>), typeof(CurrentUserAvailableClientSecurityRuleSource<>))
            .AddScoped(typeof(IAvailableClientSecurityRuleSourceFactory<>), typeof(AvailableClientSecurityRuleSourceFactory<>))

            .AddSingletonFrom((IClientSecurityRuleInfoSource source) => new ClientSecurityRuleScopeInfo(ClientSecurityRuleScope.Root, source.Rules))
            .AddSingleton<IClientSecurityRuleScopeExpander, ClientSecurityRuleScopeExpander>()

            .AddSingleton<IClientSecurityRuleScopeFactory, ClientSecurityRuleScopeFactory>();
    }
}