import { useCallback, useMemo } from 'react';
import useRemote from './useRemote';
import { useAuth } from '../context/AuthContext';

/** Users the caller may see, as a list and as a lookup from id to email. */
export function useUsers() {
  const { apiClient, can } = useAuth();
  const remote = useRemote(() => apiClient.list('users', { ordering: 'NameAscending', maxResults: 1000 }), [apiClient], { enabled: can('User', 'Read') });
  const users = useMemo(() => (remote.data && remote.data.items) || [], [remote.data]);
  const emails = useMemo(() => new Map(users.map((u) => [u.Id, u.Email])), [users]);
  const emailOf = useCallback((id) => emails.get(id) || id, [emails]);
  return { users, emailOf };
}

/** Roles the caller may see. */
export function useRoles() {
  const { apiClient, can } = useAuth();
  const remote = useRemote(() => apiClient.list('roles', { ordering: 'NameAscending', maxResults: 1000 }), [apiClient], { enabled: can('Role', 'Read') });
  return useMemo(() => (remote.data && remote.data.items) || [], [remote.data]);
}

export default useUsers;
