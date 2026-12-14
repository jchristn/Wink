import { BrowserRouter, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { AuthProvider, useAuth } from './context/AuthContext';
import { ThemeProvider } from './context/ThemeContext';
import { ToastProvider } from './context/ToastContext';
import DashboardLayout from './components/DashboardLayout';
import { LoadingState } from './components/States';
import LoginView from './views/LoginView';
import HomeView from './views/HomeView';
import LiveView from './views/LiveView';
import EventsView from './views/EventsView';
import TimelineView from './views/TimelineView';
import MotionRedirect from './views/MotionRedirect';
import CamerasView from './views/CamerasView';
import CameraView from './views/CameraView';
import FootageView from './views/FootageView';
import ClipsView from './views/ClipsView';
import AiView from './views/AiView';
import AlertPhonesView from './views/AlertPhonesView';
import AlertChannelsView from './views/AlertChannelsView';
import AlertHistoryView from './views/AlertHistoryView';
import UsersView from './views/UsersView';
import CredentialsView from './views/CredentialsView';
import SessionsView from './views/SessionsView';
import AuditView from './views/AuditView';
import RequestHistoryView from './views/RequestHistoryView';
import ApiExplorerView from './views/ApiExplorerView';
import SettingsView from './views/SettingsView';
import ServerInfoView from './views/ServerInfoView';
import NotFoundView from './views/NotFoundView';
import SharedClipView from './views/SharedClipView';

function FullPageLoading() {
  const { t } = useTranslation();
  return (
    <div className="app-loading">
      <LoadingState label={t('login.restoring')} />
    </div>
  );
}

/** Requires an authenticated session; otherwise redirects to /login, remembering the target. */
export function PrivateRoute({ children }) {
  const { isAuthenticated, isLoading } = useAuth();
  const location = useLocation();
  if (isLoading) return <FullPageLoading />;
  return isAuthenticated ? children : <Navigate to="/login" state={{ from: location }} replace />;
}

function PublicRoute({ children }) {
  const { isAuthenticated, isLoading } = useAuth();
  const location = useLocation();
  if (isLoading) return <FullPageLoading />;
  if (!isAuthenticated) return children;
  const from = location.state && location.state.from;
  const target = from && from.pathname && from.pathname.startsWith('/dashboard') ? from.pathname + (from.search || '') : '/dashboard/home';
  return <Navigate to={target} replace />;
}

export function AppRoutes() {
  return (
    <Routes>
      <Route
        path="/login"
        element={
          <PublicRoute>
            <LoginView />
          </PublicRoute>
        }
      />
      <Route
        path="/dashboard"
        element={
          <PrivateRoute>
            <DashboardLayout />
          </PrivateRoute>
        }
      >
        <Route index element={<Navigate to="home" replace />} />
        <Route path="home" element={<HomeView />} />
        <Route path="live" element={<LiveView />} />
        <Route path="events" element={<EventsView />} />
        <Route path="motion" element={<MotionRedirect />} />
        <Route path="timeline" element={<TimelineView />} />
        <Route path="footage" element={<FootageView />} />
        <Route path="clips" element={<ClipsView />} />
        <Route path="cameras" element={<CamerasView />} />
        <Route path="cameras/:id" element={<CameraView />} />
        <Route path="ai" element={<AiView />} />
        <Route path="alerts" element={<AlertPhonesView />} />
        <Route path="alerts/channels" element={<AlertChannelsView />} />
        <Route path="alerts/history" element={<AlertHistoryView />} />
        <Route path="users" element={<UsersView />} />
        <Route path="credentials" element={<CredentialsView />} />
        <Route path="sessions" element={<SessionsView />} />
        <Route path="audit" element={<AuditView />} />
        <Route path="request-history" element={<RequestHistoryView />} />
        <Route path="api-explorer" element={<ApiExplorerView />} />
        <Route path="settings" element={<SettingsView />} />
        <Route path="server" element={<ServerInfoView />} />
        <Route path="*" element={<NotFoundView />} />
      </Route>
      <Route path="/share/:key" element={<SharedClipView />} />
      <Route path="/" element={<Navigate to="/dashboard/home" replace />} />
      <Route path="*" element={<Navigate to="/dashboard/home" replace />} />
    </Routes>
  );
}

function App() {
  return (
    <ThemeProvider>
      <ToastProvider>
        <AuthProvider>
          <BrowserRouter>
            <AppRoutes />
          </BrowserRouter>
        </AuthProvider>
      </ToastProvider>
    </ThemeProvider>
  );
}

export default App;
