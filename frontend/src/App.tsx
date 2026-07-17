import { lazy, Suspense } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AppShell } from './components/AppShell';
import { HomePage } from './components/HomePage';
import { AuthCallback } from './components/AuthCallback';
import { PwaUpdater } from './components/PwaUpdater';
import { OverviewSkeleton, StatsRowSkeleton, WidgetSkeleton } from './components/skeletons';
import './index.css';

const UserDashboard = lazy(() =>
  import('./components/UserDashboard').then((m) => ({ default: m.UserDashboard }))
);
const OrgDashboard = lazy(() =>
  import('./components/OrgDashboard').then((m) => ({ default: m.OrgDashboard }))
);

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      refetchOnWindowFocus: false,
      retry: 1,
      staleTime: 5 * 60 * 1000,
    },
  },
});

function DashboardFallback() {
  return (
    <div className="space-y-6" role="status" aria-label="Loading dashboard">
      <OverviewSkeleton />
      <StatsRowSkeleton />
      <WidgetSkeleton height="h-40" />
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <WidgetSkeleton height="h-64" />
        <WidgetSkeleton height="h-64" />
      </div>
    </div>
  );
}

function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        <Routes>
          <Route element={<AppShell />}>
            <Route index element={<HomePage />} />
            <Route
              path="user/:username"
              element={
                <Suspense fallback={<DashboardFallback />}>
                  <UserDashboard />
                </Suspense>
              }
            />
            <Route
              path="org/:org"
              element={
                <Suspense fallback={<DashboardFallback />}>
                  <OrgDashboard />
                </Suspense>
              }
            />
            <Route path="auth/callback" element={<AuthCallback />} />
            <Route path="*" element={<Navigate to="/" replace />} />
          </Route>
        </Routes>
        <PwaUpdater />
      </BrowserRouter>
    </QueryClientProvider>
  );
}

export default App;
