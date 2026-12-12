/** Translation key for a caller's level of access. */
export function roleKey(principal) {
  if (principal && principal.IsAdmin) return 'roles.admin';
  if (principal && principal.IsTenantAdmin) return 'roles.tenantAdmin';
  return 'roles.member';
}
