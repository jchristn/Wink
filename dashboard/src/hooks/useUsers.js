import { useCallback, useMemo } from 'react';
import useRemote from './useRemote';
import { useAuth } from '../context/AuthContext';

/** Everyone who can sign in, as a list and as a lookup from id to email. */
export function useUsers() {
  const { apiClient } = useAuth();
  const remote = useRemote(() => apiClient.list('users', { ordering: 'NameAscending', maxResults: 1000 }), [apiClient]);
  const users = useMemo(() => (remote.data && remote.data.items) || [], [remote.data]);
  const emails = useMemo(() => new Map(users.map((u) => [u.Id, u.Email])), [users]);
  const emailOf = useCallback((id) => emails.get(id) || id, [emails]);
  return { users, emailOf };
}

export default useUsers;
