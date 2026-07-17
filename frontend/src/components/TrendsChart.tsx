import {
  LineChart,
  Line,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  ResponsiveContainer,
  Legend,
} from 'recharts';

interface LanguageStat {
  language: string;
  bytes: number;
  percentage: number;
}

interface TrendMetricPoint {
  capturedAt: string;
  followers: number;
  totalStars: number;
  totalForks: number;
  publicRepos: number;
  totalContributions: number;
}

interface TrendLanguagePoint {
  capturedAt: string;
  languages: LanguageStat[];
}

interface TrendsData {
  login: string;
  metrics: TrendMetricPoint[];
  languages?: TrendLanguagePoint[];
  message?: string;
}

interface Props {
  data: TrendsData;
}

const LANG_COLORS = ['#3178c6', '#f1e05a', '#3572A5', '#178600', '#dea584', '#f34b7d'];

export function TrendsChart({ data }: Props) {
  if (!data.metrics || data.metrics.length === 0) {
    return (
      <div className="text-sm text-gray-500 dark:text-gray-400 space-y-1">
        <p>No historical snapshots yet.</p>
        <p>
          {data.message ||
            'Snapshots are saved daily when this profile is viewed, and by a background job every few hours.'}
        </p>
      </div>
    );
  }

  const chartData = data.metrics.map((m) => ({
    date: new Date(m.capturedAt).toLocaleDateString('en-US', { month: 'short', day: 'numeric' }),
    followers: m.followers,
    stars: m.totalStars,
    forks: m.totalForks,
    repos: m.publicRepos,
    contributions: m.totalContributions,
  }));

  const first = data.metrics[0];
  const last = data.metrics[data.metrics.length - 1];
  const followerDelta = last.followers - first.followers;
  const starsDelta = last.totalStars - first.totalStars;

  const topLanguages = pickTopLanguages(data.languages ?? [], 4);
  const languageChartData = (data.languages ?? []).map((point) => {
    const row: Record<string, string | number> = {
      date: new Date(point.capturedAt).toLocaleDateString('en-US', { month: 'short', day: 'numeric' }),
    };
    for (const lang of topLanguages) {
      row[lang] = point.languages.find((l) => l.language === lang)?.percentage ?? 0;
    }
    return row;
  });

  return (
    <div className="space-y-8">
      <div>
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 mb-4 text-center">
          <div className="bg-blue-50 dark:bg-blue-900/30 rounded-lg p-3">
            <div className="text-lg font-bold text-blue-600 dark:text-blue-400">
              {followerDelta >= 0 ? '+' : ''}
              {followerDelta}
            </div>
            <div className="text-xs text-gray-600 dark:text-gray-400">Followers delta</div>
          </div>
          <div className="bg-amber-50 dark:bg-amber-900/30 rounded-lg p-3">
            <div className="text-lg font-bold text-amber-600 dark:text-amber-400">
              {starsDelta >= 0 ? '+' : ''}
              {starsDelta}
            </div>
            <div className="text-xs text-gray-600 dark:text-gray-400">Stars delta</div>
          </div>
          <div className="bg-emerald-50 dark:bg-emerald-900/30 rounded-lg p-3">
            <div className="text-lg font-bold text-emerald-600 dark:text-emerald-400">{last.followers}</div>
            <div className="text-xs text-gray-600 dark:text-gray-400">Followers now</div>
          </div>
          <div className="bg-purple-50 dark:bg-purple-900/30 rounded-lg p-3">
            <div className="text-lg font-bold text-purple-600 dark:text-purple-400">{last.totalStars}</div>
            <div className="text-xs text-gray-600 dark:text-gray-400">Stars now</div>
          </div>
        </div>

        <ResponsiveContainer width="100%" height={260}>
          <LineChart data={chartData}>
            <CartesianGrid strokeDasharray="3 3" stroke="rgb(156 163 175 / 0.2)" />
            <XAxis dataKey="date" tick={{ fontSize: 11, fill: 'currentColor' }} className="text-gray-600 dark:text-gray-400" />
            <YAxis tick={{ fontSize: 11, fill: 'currentColor' }} className="text-gray-600 dark:text-gray-400" />
            <Tooltip />
            <Legend />
            <Line type="monotone" dataKey="followers" stroke="#3b82f6" strokeWidth={2} dot={{ r: 3 }} name="Followers" />
            <Line type="monotone" dataKey="stars" stroke="#f59e0b" strokeWidth={2} dot={{ r: 3 }} name="Stars" />
            <Line type="monotone" dataKey="forks" stroke="#8b5cf6" strokeWidth={2} dot={{ r: 3 }} name="Forks" />
          </LineChart>
        </ResponsiveContainer>
      </div>

      {topLanguages.length > 0 && languageChartData.length > 1 && (
        <div>
          <h3 className="text-sm font-semibold text-gray-700 dark:text-gray-300 mb-3">Language mix over time (%)</h3>
          <ResponsiveContainer width="100%" height={220}>
            <LineChart data={languageChartData}>
              <CartesianGrid strokeDasharray="3 3" stroke="rgb(156 163 175 / 0.2)" />
              <XAxis dataKey="date" tick={{ fontSize: 11, fill: 'currentColor' }} />
              <YAxis tick={{ fontSize: 11, fill: 'currentColor' }} unit="%" />
              <Tooltip />
              <Legend />
              {topLanguages.map((lang, i) => (
                <Line
                  key={lang}
                  type="monotone"
                  dataKey={lang}
                  stroke={LANG_COLORS[i % LANG_COLORS.length]}
                  strokeWidth={2}
                  dot={{ r: 2 }}
                />
              ))}
            </LineChart>
          </ResponsiveContainer>
        </div>
      )}

      <details className="mt-2">
        <summary className="cursor-pointer text-sm text-blue-600 dark:text-blue-400 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 rounded">
          Trends data table
        </summary>
        <div className="mt-2 overflow-x-auto max-h-48 overflow-y-auto">
          <table className="min-w-full text-sm text-left">
            <caption className="sr-only">Historical followers, stars and forks by snapshot date</caption>
            <thead>
              <tr className="border-b border-gray-200 dark:border-gray-700">
                <th scope="col" className="py-2 pr-3 font-semibold">Date</th>
                <th scope="col" className="py-2 pr-3 font-semibold">Followers</th>
                <th scope="col" className="py-2 pr-3 font-semibold">Stars</th>
                <th scope="col" className="py-2 font-semibold">Forks</th>
              </tr>
            </thead>
            <tbody>
              {data.metrics.map((m) => (
                <tr key={m.capturedAt} className="border-b border-gray-100 dark:border-gray-800">
                  <td className="py-2 pr-3">{new Date(m.capturedAt).toLocaleDateString()}</td>
                  <td className="py-2 pr-3">{m.followers}</td>
                  <td className="py-2 pr-3">{m.totalStars}</td>
                  <td className="py-2">{m.totalForks}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>

      <p className="text-xs text-gray-500 dark:text-gray-400 mt-3">
        Based on {data.metrics.length} daily snapshot{data.metrics.length === 1 ? '' : 's'} stored in PostgreSQL.
      </p>
    </div>
  );
}

function pickTopLanguages(points: TrendLanguagePoint[], n: number): string[] {
  const totals = new Map<string, number>();
  for (const point of points) {
    for (const lang of point.languages) {
      totals.set(lang.language, (totals.get(lang.language) ?? 0) + lang.percentage);
    }
  }
  return [...totals.entries()]
    .sort((a, b) => b[1] - a[1])
    .slice(0, n)
    .map(([name]) => name);
}
