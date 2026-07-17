interface SkeletonProps {
  className?: string;
}

export function Skeleton({ className = '' }: SkeletonProps) {
  return (
    <div
      className={`animate-pulse rounded-md bg-gray-200/80 dark:bg-gray-700/80 ${className}`}
      aria-hidden="true"
    />
  );
}

export function OverviewSkeleton() {
  return (
    <div
      className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700"
      role="status"
      aria-label="Loading profile"
    >
      <div className="flex flex-col sm:flex-row gap-4 items-start">
        <Skeleton className="w-20 h-20 rounded-full shrink-0" />
        <div className="flex-1 w-full space-y-3">
          <Skeleton className="h-7 w-48" />
          <Skeleton className="h-4 w-full max-w-md" />
          <Skeleton className="h-4 w-2/3 max-w-sm" />
          <div className="flex gap-3 pt-2">
            <Skeleton className="h-8 w-20" />
            <Skeleton className="h-8 w-20" />
            <Skeleton className="h-8 w-20" />
          </div>
        </div>
      </div>
    </div>
  );
}

export function StatsRowSkeleton() {
  return (
    <div
      className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4"
      role="status"
      aria-label="Loading stats"
    >
      {Array.from({ length: 4 }).map((_, i) => (
        <div
          key={i}
          className="bg-white dark:bg-gray-800 p-4 rounded-xl shadow border border-gray-100 dark:border-gray-700"
        >
          <Skeleton className="h-3 w-24 mb-3" />
          <Skeleton className="h-8 w-16" />
        </div>
      ))}
    </div>
  );
}

export function WidgetSkeleton({
  title,
  height = 'h-64',
}: {
  title?: string;
  height?: string;
}) {
  return (
    <div
      className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700"
      role="status"
      aria-label={title ? `Loading ${title}` : 'Loading widget'}
    >
      {title ? (
        <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-4">{title}</h2>
      ) : (
        <Skeleton className="h-6 w-40 mb-4" />
      )}
      <Skeleton className={`w-full ${height}`} />
    </div>
  );
}

export function ChartSkeleton({ height = 'h-[300px]' }: { height?: string }) {
  return (
    <div role="status" aria-label="Loading chart" className="space-y-3">
      <Skeleton className={`w-full ${height}`} />
      <div className="grid grid-cols-2 gap-2">
        <Skeleton className="h-4 w-full" />
        <Skeleton className="h-4 w-full" />
      </div>
    </div>
  );
}

export function RepoListSkeleton() {
  return (
    <div
      className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700"
      role="status"
      aria-label="Loading repositories"
    >
      <Skeleton className="h-6 w-48 mb-6" />
      <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
        {Array.from({ length: 4 }).map((_, i) => (
          <div key={i} className="p-5 rounded-lg border border-gray-200 dark:border-gray-700 space-y-3">
            <Skeleton className="h-5 w-1/2" />
            <Skeleton className="h-4 w-full" />
            <Skeleton className="h-4 w-3/4" />
            <Skeleton className="h-3 w-24" />
          </div>
        ))}
      </div>
    </div>
  );
}
