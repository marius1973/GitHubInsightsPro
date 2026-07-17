import { useEffect, RefObject, Suspense, lazy } from 'react';
import { useOutletContext, useParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { api, getApiError } from '../api/client';
import { OverviewCard } from './OverviewCard';
import { StatsCard } from './StatsCard';
import { ApiErrorState } from './ApiErrorState';
import { useAuth } from '../hooks/useAuth';
import { LazyActivityChart, LazyLanguageChart, LazyTrendsChart } from './lazyCharts';
import { VirtualizedRepoList } from './VirtualizedRepoList';
import {
  OverviewSkeleton,
  RepoListSkeleton,
  StatsRowSkeleton,
  WidgetSkeleton,
} from './skeletons';

const ContributionHeatmap = lazy(() =>
  import('./ContributionHeatmap').then((m) => ({ default: m.ContributionHeatmap }))
);
const SharePanel = lazy(() =>
  import('./SharePanel').then((m) => ({ default: m.SharePanel }))
);

interface UserData {
  username: string;
  name: string;
  avatarUrl: string;
  bio: string;
  company: string;
  location: string;
  publicRepos: number;
  followers: number;
  following: number;
  totalStars: number;
  totalForks: number;
  repositories: Array<{
    id: number;
    name: string;
    description: string;
    stargazersCount: number;
    forksCount: number;
    language: string;
    updatedAt: string;
    htmlUrl: string;
  }>;
}

interface OutletCtx {
  exportRef: RefObject<HTMLDivElement>;
}

export function UserDashboard() {
  const { username = '' } = useParams();
  const { exportRef } = useOutletContext<OutletCtx>();
  const { login } = useAuth();

  useEffect(() => {
    document.title = username ? `@${username} · GitHub Insights Pro` : 'GitHub Insights Pro';
  }, [username]);

  const userQuery = useQuery({
    queryKey: ['user', username],
    queryFn: () => api.get<UserData>(`/user/${username}`).then((r) => r.data),
    enabled: !!username,
    retry: 1,
  });

  const ready = !!username && !userQuery.isError;

  const languagesQuery = useQuery({
    queryKey: ['languages', username],
    queryFn: () => api.get(`/user/${username}/languages`).then((r) => r.data),
    enabled: ready && userQuery.isSuccess,
  });

  const activityQuery = useQuery({
    queryKey: ['activity', username],
    queryFn: () => api.get(`/user/${username}/activity`).then((r) => r.data),
    enabled: ready && userQuery.isSuccess,
  });

  const statsQuery = useQuery({
    queryKey: ['stats', username],
    queryFn: () => api.get(`/user/${username}/stats`).then((r) => r.data),
    enabled: ready && userQuery.isSuccess,
  });

  const contributionsQuery = useQuery({
    queryKey: ['contributions', username],
    queryFn: () => api.get(`/user/${username}/contributions`).then((r) => r.data),
    enabled: ready && userQuery.isSuccess,
  });

  const trendsQuery = useQuery({
    queryKey: ['trends', username],
    queryFn: () => api.get(`/user/${username}/trends?days=90`).then((r) => r.data),
    enabled: ready && userQuery.isSuccess,
  });

  if (userQuery.error && !userQuery.data) {
    const { status, body } = getApiError(userQuery.error);
    return (
      <ApiErrorState
        status={status}
        body={body}
        entityLabel="User"
        entityName={username}
        onRetry={() => void userQuery.refetch()}
        onSignIn={login}
      />
    );
  }

  const userData = userQuery.data;

  return (
    <div ref={exportRef} className="space-y-6 animate-fadeIn">
      {userQuery.isLoading || !userData ? (
        <OverviewSkeleton />
      ) : (
        <OverviewCard user={userData} />
      )}

      {statsQuery.isLoading ? (
        <StatsRowSkeleton />
      ) : statsQuery.data ? (
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          <StatsCard title="Total Commits" value={statsQuery.data.totalCommits} icon="code" color="blue" />
          <StatsCard title="Pull Requests" value={statsQuery.data.totalPRs} icon="git-pull-request" color="purple" />
          <StatsCard title="Current Streak" value={statsQuery.data.currentStreak + ' days'} icon="fire" color="orange" />
          <StatsCard title="Languages" value={statsQuery.data.languagesCount} icon="code-branch" color="green" />
        </div>
      ) : null}

      {userData && (
        <Suspense fallback={<WidgetSkeleton title="Share & embed" height="h-40" />}>
          <SharePanel username={username} />
        </Suspense>
      )}

      {contributionsQuery.isLoading ? (
        <WidgetSkeleton title="Contribution Heatmap" height="h-36" />
      ) : contributionsQuery.data ? (
        <div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700">
          <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-4">Contribution Heatmap</h2>
          <Suspense fallback={<WidgetSkeleton height="h-36" />}>
            <ContributionHeatmap data={contributionsQuery.data} />
          </Suspense>
        </div>
      ) : null}

      {trendsQuery.isLoading ? (
        <WidgetSkeleton title="Historical Trends" height="h-64" />
      ) : trendsQuery.data ? (
        <div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700">
          <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-4">Historical Trends</h2>
          <LazyTrendsChart data={trendsQuery.data} />
        </div>
      ) : null}

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        {languagesQuery.isLoading ? (
          <WidgetSkeleton title="Languages Used" height="h-[300px]" />
        ) : languagesQuery.data && languagesQuery.data.length > 0 ? (
          <div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700">
            <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-4">Languages Used</h2>
            <LazyLanguageChart data={languagesQuery.data} />
          </div>
        ) : null}

        {activityQuery.isLoading ? (
          <WidgetSkeleton title="Recent Activity" height="h-[250px]" />
        ) : activityQuery.data && activityQuery.data.length > 0 ? (
          <div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700">
            <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-4">Recent Activity</h2>
            <LazyActivityChart data={activityQuery.data} />
          </div>
        ) : null}
      </div>

      {userQuery.isLoading || !userData ? (
        <RepoListSkeleton />
      ) : (
        <div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700">
          <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-6">Repositories</h2>
          <VirtualizedRepoList repos={userData.repositories} />
        </div>
      )}
    </div>
  );
}
