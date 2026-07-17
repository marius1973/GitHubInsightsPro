import { useEffect, RefObject, Suspense, lazy } from 'react';
import { useOutletContext, useParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { api, getApiError } from '../api/client';
import { OrgOverviewCard } from './OrgOverviewCard';
import { StatsCard } from './StatsCard';
import { ApiErrorState } from './ApiErrorState';
import { useAuth } from '../hooks/useAuth';
import { LazyLanguageChart, LazyTrendsChart } from './lazyCharts';
import { VirtualizedRepoList } from './VirtualizedRepoList';
import {
  OverviewSkeleton,
  RepoListSkeleton,
  StatsRowSkeleton,
  WidgetSkeleton,
} from './skeletons';

const MembersListLazy = lazy(() =>
  import('./MembersList').then((m) => ({ default: m.MembersList }))
);

interface OrgData {
  login: string;
  name: string;
  avatarUrl: string;
  description: string;
  location?: string;
  blog?: string;
  publicRepos: number;
  followers: number;
  following: number;
  totalStars: number;
  totalForks: number;
  totalOpenIssues: number;
  repoCount: number;
  htmlUrl: string;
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

interface OrgStats {
  totalRepos: number;
  activeRepos: number;
  archivedRepos: number;
  totalStars: number;
  totalOpenIssues: number;
  avgStarsPerRepo: number;
  languagesCount: number;
  mostStarredRepo: string;
  mostForkedRepo: string;
  reposCreatedLastYear: number;
}

interface OutletCtx {
  exportRef: RefObject<HTMLDivElement>;
}

export function OrgDashboard() {
  const { org: orgName = '' } = useParams();
  const { exportRef } = useOutletContext<OutletCtx>();
  const { login } = useAuth();

  useEffect(() => {
    document.title = orgName ? `${orgName} · GitHub Insights Pro` : 'GitHub Insights Pro';
  }, [orgName]);

  const orgQuery = useQuery({
    queryKey: ['org', orgName],
    queryFn: () => api.get<OrgData>(`/org/${orgName}`).then((r) => r.data),
    enabled: !!orgName,
    retry: 1,
  });

  const ready = !!orgName && !orgQuery.isError;

  const languagesQuery = useQuery({
    queryKey: ['org-languages', orgName],
    queryFn: () => api.get(`/org/${orgName}/languages`).then((r) => r.data),
    enabled: ready && orgQuery.isSuccess,
  });

  const statsQuery = useQuery<OrgStats>({
    queryKey: ['org-stats', orgName],
    queryFn: () => api.get(`/org/${orgName}/stats`).then((r) => r.data),
    enabled: ready && orgQuery.isSuccess,
  });

  const membersQuery = useQuery({
    queryKey: ['org-members', orgName],
    queryFn: () => api.get(`/org/${orgName}/members`).then((r) => r.data),
    enabled: ready && orgQuery.isSuccess,
  });

  const trendsQuery = useQuery({
    queryKey: ['org-trends', orgName],
    queryFn: () => api.get(`/org/${orgName}/trends?days=90`).then((r) => r.data),
    enabled: ready && orgQuery.isSuccess,
  });

  if (orgQuery.error && !orgQuery.data) {
    const { status, body } = getApiError(orgQuery.error);
    return (
      <ApiErrorState
        status={status}
        body={body}
        entityLabel="Organization"
        entityName={orgName}
        onRetry={() => void orgQuery.refetch()}
        onSignIn={login}
      />
    );
  }

  const orgData = orgQuery.data;

  return (
    <div ref={exportRef} className="space-y-6 animate-fadeIn">
      {orgQuery.isLoading || !orgData ? (
        <OverviewSkeleton />
      ) : (
        <OrgOverviewCard org={orgData} />
      )}

      {statsQuery.isLoading ? (
        <StatsRowSkeleton />
      ) : statsQuery.data ? (
        <>
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
            <StatsCard title="Active Repos" value={statsQuery.data.activeRepos} icon="archive" color="green" />
            <StatsCard title="Total Stars" value={statsQuery.data.totalStars.toLocaleString()} icon="star" color="orange" />
            <StatsCard title="Open Issues" value={statsQuery.data.totalOpenIssues.toLocaleString()} icon="bug" color="red" />
            <StatsCard title="Languages" value={statsQuery.data.languagesCount} icon="code-branch" color="purple" />
          </div>
          <div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700">
            <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-4">Organization Insights</h2>
            <div className="grid grid-cols-2 md:grid-cols-4 gap-4 text-sm">
              <InsightItem label="Avg stars per repo" value={statsQuery.data.avgStarsPerRepo.toString()} />
              <InsightItem label="Archived repos" value={statsQuery.data.archivedRepos.toString()} />
              <InsightItem label="Repos created last year" value={statsQuery.data.reposCreatedLastYear.toString()} />
              <InsightItem label="Most starred" value={statsQuery.data.mostStarredRepo || '—'} />
            </div>
          </div>
        </>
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
          <WidgetSkeleton title="Languages across all repos" height="h-[300px]" />
        ) : languagesQuery.data && languagesQuery.data.length > 0 ? (
          <div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700">
            <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-4">Languages across all repos</h2>
            <LazyLanguageChart data={languagesQuery.data} />
          </div>
        ) : null}

        {membersQuery.isLoading ? (
          <WidgetSkeleton title="Top public members" height="h-48" />
        ) : membersQuery.data && membersQuery.data.length > 0 ? (
          <div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700">
            <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-4">Top public members</h2>
            <Suspense fallback={<WidgetSkeleton height="h-40" />}>
              <MembersListLazy members={membersQuery.data} />
            </Suspense>
          </div>
        ) : null}
      </div>

      {orgQuery.isLoading || !orgData ? (
        <RepoListSkeleton />
      ) : (
        <div className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700">
          <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-6">Repositories</h2>
          <VirtualizedRepoList repos={orgData.repositories} />
        </div>
      )}
    </div>
  );
}

function InsightItem({ label, value }: { label: string; value: string }) {
  return (
    <div className="bg-gray-50 dark:bg-gray-900/40 rounded-lg p-3">
      <div className="text-xs text-gray-500 dark:text-gray-400 mb-1">{label}</div>
      <div className="font-semibold text-gray-800 dark:text-gray-100 truncate">{value}</div>
    </div>
  );
}
