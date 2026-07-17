import { lazy, Suspense } from 'react';
import { ChartSkeleton } from './skeletons';

/**
 * Recharts is heavy. Load it only when a chart mounts on the dashboard.
 * Framer Motion is not a dependency of this app.
 */

const LanguageChart = lazy(() =>
  import('./LanguageChart').then((m) => ({ default: m.LanguageChart }))
);
const ActivityChart = lazy(() =>
  import('./ActivityChart').then((m) => ({ default: m.ActivityChart }))
);
const TrendsChart = lazy(() =>
  import('./TrendsChart').then((m) => ({ default: m.TrendsChart }))
);

// eslint-disable-next-line @typescript-eslint/no-explicit-any
export function LazyLanguageChart(props: { data: any }) {
  return (
    <Suspense fallback={<ChartSkeleton height="h-[300px]" />}>
      <LanguageChart {...props} />
    </Suspense>
  );
}

// eslint-disable-next-line @typescript-eslint/no-explicit-any
export function LazyActivityChart(props: { data: any }) {
  return (
    <Suspense fallback={<ChartSkeleton height="h-[250px]" />}>
      <ActivityChart {...props} />
    </Suspense>
  );
}

// eslint-disable-next-line @typescript-eslint/no-explicit-any
export function LazyTrendsChart(props: { data: any }) {
  return (
    <Suspense fallback={<ChartSkeleton height="h-[260px]" />}>
      <TrendsChart {...props} />
    </Suspense>
  );
}
