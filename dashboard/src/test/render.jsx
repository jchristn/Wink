// i18n-aware render helper: wraps a component in the router, a fixed auth value, and toasts.
import { render } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { TestAuthProvider } from '../context/AuthContext';
import { ToastProvider } from '../context/ToastContext';
import { ThemeProvider } from '../context/ThemeContext';

export const PERSON = { PrincipalType: 'User', PrincipalId: 'usr_1', PrincipalName: 'admin@wink', SessionId: 'ses_1', PasswordIsDefault: false };

/** Auth value for someone who is signed in. */
export function makeAuth(overrides = {}) {
  return {
    isAuthenticated: true,
    isLoading: false,
    principal: PERSON,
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
