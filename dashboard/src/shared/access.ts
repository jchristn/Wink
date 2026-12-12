// Client-side copy of the server's permission rules. It only decides what to show: the server checks every request.
import type { Operation, PermissionGrant, Principal, ResourceType } from './types';

const WRITE: Operation[] = ['Create', 'Update', 'Delete', 'Write'];

function covers(granted: Operation, wanted: Operation): boolean {
  return granted === 'All' || granted === wanted || (granted === 'Write' && WRITE.includes(wanted));
}

function matches(grant: PermissionGrant, type: ResourceType, operation: Operation, resourceId: string | null): boolean {
  if (grant.ResourceType !== 'All' && grant.ResourceType !== type) return false;
  if (!covers(grant.Operation, operation)) return false;
  return grant.Scope === 'Tenant' || resourceId === null || grant.ResourceId === resourceId;
}

/**
 * True when the caller may perform an operation. Without a resource id, a permission on any single camera counts, because
 * the page it opens is then useful.
 */
export function can(principal: Principal | null, type: ResourceType, operation: Operation, resourceId: string | null = null): boolean {
  if (!principal) return false;
  if (principal.IsAdmin || principal.IsTenantAdmin) return true;
  const grants = (principal.Permissions || []).filter((g) => matches(g, type, operation, resourceId));
  const denied = grants.some((g) => g.PermissionType === 'Deny' && (g.Scope === 'Tenant' || resourceId !== null));
  return !denied && grants.some((g) => g.PermissionType === 'Permit');
}

/** True when the caller holds a permission for the whole tenant, which adding cameras needs. */
export function canTenantWide(principal: Principal | null, type: ResourceType, operation: Operation): boolean {
  if (!principal) return false;
  if (principal.IsAdmin || principal.IsTenantAdmin) return true;
  const scoped = { ...principal, Permissions: (principal.Permissions || []).filter((g) => g.Scope === 'Tenant') };
  return can(scoped, type, operation);
}
