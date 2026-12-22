using System.Collections.Immutable;

using Anch.Core;
using Anch.GenericQueryable;
using Anch.GenericRepository;
using Anch.SecuritySystem.ExternalSystem.Management;
using Anch.SecuritySystem.Services;

namespace Anch.SecuritySystem.GeneralPermission;

/// <summary>Creates and changes the permission entities of a principal, including their restrictions.</summary>
public class PermissionManagementService<TPrincipal, TPermission, TSecurityRole, TPermissionRestriction, TSecurityContextType, TSecurityContextObjectIdent>(
    PermissionBindingInfo<TPermission, TPrincipal> bindingInfo,
    GeneralPermissionBindingInfo<TPermission, TSecurityRole> generalBindingInfo,
    GeneralPermissionRestrictionBindingInfo<TPermissionRestriction, TSecurityContextType, TSecurityContextObjectIdent, TPermission> restrictionBindingInfo,
    IPermissionSecurityRoleResolver<TPermission> permissionSecurityRoleResolver,
    IRawPermissionRestrictionLoader<TPermission> rawPermissionRestrictionLoader,
    ISecurityIdentityManager<TPermission> permissionSecurityIdentityManager,
    ISecurityRepository<TSecurityRole> securityRoleRepository,
    IQueryableSource queryableSource,
    ISecurityRoleSource securityRoleSource,
    ISecurityRepository<TSecurityContextType> securityContextTypeRepository,
    ISecurityContextInfoSource securityContextInfoSource,
    ISecurityIdentityManager<TSecurityRole> securityRoleIdentityManager,
    ISecurityIdentityManager<TSecurityContextType> securityContextTypeIdentityManager,
    ISecurityIdentityManager<TPermission> permissionIdentityManager,
    IGenericRepository genericRepository,
    ISecurityRepository<TPermission> permissionRepository)
    : IPermissionManagementService<TPrincipal, TPermission, TPermissionRestriction>

    where TPermission : class, new()
    where TSecurityRole : class
    where TPermissionRestriction : class, new()
    where TSecurityContextType : class
    where TSecurityContextObjectIdent : notnull
{
    public virtual async Task<ManagedPermission> ToManagedPermissionAsync(TPermission dbPermission, CancellationToken ct) =>
        new()
        {
            Identity = permissionSecurityIdentityManager.GetIdentity(dbPermission),
            IsVirtual = bindingInfo.IsReadonly,
            SecurityRole = permissionSecurityRoleResolver.Resolve(dbPermission),
            Period = bindingInfo.GetSafePeriod(dbPermission),
            Comment = bindingInfo.GetSafeComment(dbPermission),
            DelegatedFrom = bindingInfo.DelegatedFrom?.Getter.Invoke(dbPermission) is { } delegatedFromPermission
                ? permissionIdentityManager.GetIdentity(delegatedFromPermission)
                : SecurityIdentity.Default,
            Restrictions = (await rawPermissionRestrictionLoader.LoadAsync(dbPermission, ct)).ToImmutableDictionary()
        };

    public virtual async Task<PermissionData<TPermission, TPermissionRestriction>> CreatePermissionAsync(
        TPrincipal dbPrincipal,
        ManagedPermission managedPermission,
        CancellationToken ct)
    {
        if (managedPermission.IsVirtual || (!managedPermission.Identity.IsDefault && !managedPermission.ForceApplyIdentity))
        {
            throw new SecuritySystemException("wrong permission");
        }

        var securityRole = securityRoleSource.GetSecurityRole(managedPermission.SecurityRole);

        var dbRole = await securityRoleRepository.GetObjectAsync(securityRole.Identity, ct);

        var newDbPermission = new TPermission();

        if (!managedPermission.Identity.IsDefault)
        {
            permissionIdentityManager.SetIdentity(newDbPermission, managedPermission.Identity);
        }

        bindingInfo.Principal.Setter(newDbPermission, dbPrincipal);
        generalBindingInfo.SecurityRole.Setter(newDbPermission, dbRole);

        bindingInfo.PermissionStartDate?.Setter(newDbPermission, managedPermission.Period.StartDate);
        bindingInfo.PermissionEndDate?.Setter(newDbPermission, managedPermission.Period.EndDate);
        bindingInfo.PermissionComment?.Setter(newDbPermission, managedPermission.Comment);

        if (!managedPermission.DelegatedFrom.IsDefault)
        {
            var delegatedFromAccessors = bindingInfo.DelegatedFrom ?? throw new InvalidOperationException("Delegated Permission Binding not initialized");

            var delegatedFromPermission = await permissionRepository.GetObjectAsync(managedPermission.DelegatedFrom, ct);

            delegatedFromAccessors.Setter(newDbPermission, delegatedFromPermission);
        }

        await genericRepository.SaveAsync(newDbPermission, ct);

        var newPermissionRestrictions = await managedPermission.Restrictions.ToAsyncEnumerable().SelectMany(async (restrictionGroup, lct) =>
        {
            var securityContextTypeIdentity = securityContextInfoSource.GetSecurityContextInfo(restrictionGroup.Key).Identity;

            var dbSecurityContextType = await securityContextTypeRepository.GetObjectAsync(securityContextTypeIdentity, lct);

            return restrictionGroup.Value.Cast<TSecurityContextObjectIdent>().Select(securityContextId => new { dbSecurityContextType, securityContextId });
        }).Select(async (pair, lct) =>
        {
            var newDbPermissionRestriction = new TPermissionRestriction();

            restrictionBindingInfo.Permission.Setter(newDbPermissionRestriction, newDbPermission);
            restrictionBindingInfo.SecurityContextObjectId.Setter(newDbPermissionRestriction, pair.securityContextId);
            restrictionBindingInfo.SecurityContextType.Setter(newDbPermissionRestriction, pair.dbSecurityContextType);

            await genericRepository.SaveAsync(newDbPermissionRestriction, lct);

            return newDbPermissionRestriction;
        }).ToImmutableArrayAsync(ct);

        return new PermissionData<TPermission, TPermissionRestriction>(newDbPermission, newPermissionRestrictions);
    }

    public virtual async Task<(PermissionData<TPermission, TPermissionRestriction> PermissonData, bool Updated)> UpdatePermission(
        TPermission dbPermission,
        ManagedPermission managedPermission,
        CancellationToken ct)
    {
        if (managedPermission.IsVirtual || managedPermission.Identity.IsDefault)
        {
            throw new InvalidOperationException("wrong permission");
        }

        if (!managedPermission.DelegatedFrom.IsDefault)
        {
            var delegatedFromAccessors = bindingInfo.DelegatedFrom ?? throw new InvalidOperationException("Delegated Permission Binding not initialized");

            var delegatedFromPermission = await permissionRepository.GetObjectAsync(managedPermission.DelegatedFrom, ct);

            if (delegatedFromPermission != delegatedFromAccessors.Getter(dbPermission))
            {
                throw new SecuritySystemException("Delegated source can't be changed");
            }
        }

        var securityRole = generalBindingInfo
            .SecurityRole
            .Getter(dbPermission)
            .Pipe(securityRoleIdentityManager.GetIdentity)
            .Pipe(securityRoleSource.GetSecurityRole);

        if (securityRole != managedPermission.SecurityRole)
        {
            throw new SecuritySystemException("Permission role can't be changed");
        }

        var dbRestrictions = await queryableSource.GetQueryable<TPermissionRestriction>()
            .Where(restrictionBindingInfo.Permission.Path.Select(p => p == dbPermission))
            .GenericToListAsync(ct);

        var restrictionMergeResult = dbRestrictions.GetMergeResult<TPermissionRestriction, (TypedSecurityIdentity Key, TSecurityContextObjectIdent securityContextId), (TypedSecurityIdentity, TSecurityContextObjectIdent)>(managedPermission.Restrictions
                .ChangeKey(t => securityContextInfoSource.GetSecurityContextInfo(t).Identity)
                .SelectMany(pair => pair.Value.Cast<TSecurityContextObjectIdent>().Select(securityContextId => (pair.Key, securityContextId))),
            pr => (
                securityContextTypeIdentityManager.GetIdentity(restrictionBindingInfo.SecurityContextType.Getter(pr)),
                restrictionBindingInfo.SecurityContextObjectId.Getter(pr)),
            pair => pair);

        if (restrictionMergeResult.IsEmpty
            && (bindingInfo.PermissionComment is null || bindingInfo.PermissionComment.Getter(dbPermission) == managedPermission.Comment)
            && (bindingInfo.PermissionStartDate is null || bindingInfo.PermissionStartDate.Getter(dbPermission) == managedPermission.Period.StartDate)
            && (bindingInfo.PermissionEndDate is null || bindingInfo.PermissionEndDate.Getter(dbPermission) == managedPermission.Period.EndDate))
        {
            var permissionData = new PermissionData<TPermission, TPermissionRestriction>(
                dbPermission,
                restrictionMergeResult.CombineItems.Select(v => v.Item1));

            return (permissionData, false);
        }
        else
        {
            bindingInfo.PermissionComment?.Setter.Invoke(dbPermission, managedPermission.Comment);
            bindingInfo.PermissionStartDate?.Setter.Invoke(dbPermission, managedPermission.Period.StartDate);
            bindingInfo.PermissionEndDate?.Setter.Invoke(dbPermission, managedPermission.Period.EndDate);

            var newPermissionRestrictions = await restrictionMergeResult.AddingItems.ToAsyncEnumerable().Select(async (restriction, lct) =>
            {
                var dbSecurityContextType =
                    await securityContextTypeRepository.GetObjectAsync(restriction.Key, lct);

                var newPermissionRestriction = new TPermissionRestriction();

                restrictionBindingInfo.Permission.Setter(newPermissionRestriction, dbPermission);
                restrictionBindingInfo.SecurityContextObjectId.Setter(newPermissionRestriction, restriction.securityContextId);
                restrictionBindingInfo.SecurityContextType.Setter(newPermissionRestriction, dbSecurityContextType);

                await genericRepository.SaveAsync(newPermissionRestriction, lct);

                return newPermissionRestriction;
            }).ToArrayAsync(ct);

            foreach (var dbRestriction in restrictionMergeResult.RemovingItems)
            {
                await genericRepository.RemoveAsync(dbRestriction, ct);
            }

            var permissionData = new PermissionData<TPermission, TPermissionRestriction>(dbPermission,
                [.. restrictionMergeResult.CombineItems.Select(v => v.Item1), .. newPermissionRestrictions]);

            await genericRepository.SaveAsync(dbPermission, ct);

            return (permissionData, true);
        }
    }
}