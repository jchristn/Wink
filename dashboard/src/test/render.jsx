// i18n-aware render helper: wraps a component in the router, a fixed auth value, and toasts.
import { render } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { can, canTenantWide } from '../shared/access';
import { TestAuthProvider } from '../context/AuthContext';
import { ToastProvider } from '../context/ToastContext';
import { ThemeProvider } from '../context/ThemeContext';

export const ADMIN = { PrincipalType: 'User', PrincipalId: 'usr_1', PrincipalName: 'admin@wink.local', TenantId: 'ten_1', TenantName: 'Home', IsAdmin: true, IsTenantAdmin: true, Permissions: [] };

/** Auth value for a principal, with the real permission rules. */
export function makeAuth(principal = ADMIN, overrides = {}) {
  return {
    isAuthenticated: true,
    isLoading: false,
    isAdmin: principal.IsAdmin,
    principal,
    can: (...args) => can(principal, ...args),
    canTenantWide: (...args) => canTenantWide(principal, ...args),
    serverUrl: 'http://127.0.0.1:8800',
    apiClient: null,
    ...overrides
  };
}

export function renderWithProviders(ui, { auth = makeAuth(), route = '/', path = '*' } = {}) {
  return render(
    <ThemeProvider>
      <ToastProvider>
        <TestAuthProvider value={auth}>
          <MemoryRouter initialEntries={[route]}>
            <Routes>
              <Route path={path} element={ui} />
            </Routes>
          </MemoryRouter>
        </TestAuthProvider>
      </ToastProvider>
    </ThemeProvider>
  );
}
