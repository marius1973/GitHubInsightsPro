import { BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip, ResponsiveContainer } from 'recharts';

interface ActivityData {
  date: string;
  count: number;
}

interface Props {
  data: ActivityData[];
}

export function ActivityChart({ data }: Props) {
  const chartData = data.slice(-30).map((item) => ({
    date: new Date(item.date + 'T00:00:00').toLocaleDateString('en-US', { month: 'short', day: 'numeric' }),
    commits: item.count,
    fullDate: item.date,
  }));

  const CustomTooltip = ({ active, payload }: any) => {
    if (active && payload && payload.length) {
      return (
        <div className="bg-white dark:bg-gray-800 p-3 rounded-lg shadow-lg border border-gray-200 dark:border-gray-700">
          <p className="font-semibold text-gray-800 dark:text-gray-100">{payload[0].payload.fullDate}</p>
          <p className="text-sm text-blue-600 dark:text-blue-400">
            {payload[0].value} contribution{payload[0].value !== 1 ? 's' : ''}
          </p>
        </div>
      );
    }
    return null;
  };

  const maxCommits = chartData.length ? Math.max(...chartData.map((d) => d.commits)) : 0;
  const totalCommits = chartData.reduce((sum, d) => sum + d.commits, 0);

  return (
    <div>
      <div
        role="img"
        aria-label={`Contribution activity bar chart for the last ${chartData.length} days. Total ${totalCommits}, max ${maxCommits} in a day.`}
        className="outline-none focus-visible:ring-2 focus-visible:ring-blue-500 rounded-lg"
        tabIndex={0}
      >
        <ResponsiveContainer width="100%" height={250}>
          <BarChart data={chartData}>
            <CartesianGrid strokeDasharray="3 3" stroke="rgb(156 163 175 / 0.2)" />
            <XAxis
              dataKey="date"
              tick={{ fontSize: 12, fill: 'currentColor' }}
              angle={-45}
              textAnchor="end"
              height={80}
            />
            <YAxis tick={{ fontSize: 12, fill: 'currentColor' }} />
            <Tooltip content={<CustomTooltip />} cursor={{ fill: 'rgba(59, 130, 246, 0.1)' }} />
            <Bar dataKey="commits" fill="url(#colorGradient)" radius={[8, 8, 0, 0]} isAnimationActive={false} />
            <defs>
              <linearGradient id="colorGradient" x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stopColor="#3b82f6" stopOpacity={0.8} />
                <stop offset="100%" stopColor="#6366f1" stopOpacity={0.8} />
              </linearGradient>
            </defs>
          </BarChart>
        </ResponsiveContainer>
      </div>

      <div className="mt-4 grid grid-cols-3 gap-3 text-center">
        <div className="bg-blue-50 dark:bg-blue-900/30 rounded-lg p-3">
          <div className="text-xl font-bold text-blue-600 dark:text-blue-400">{totalCommits}</div>
          <div className="text-xs text-gray-600 dark:text-gray-400">Total</div>
        </div>
        <div className="bg-indigo-50 dark:bg-indigo-900/30 rounded-lg p-3">
          <div className="text-xl font-bold text-indigo-600 dark:text-indigo-400">
            {chartData.length ? (totalCommits / chartData.length).toFixed(1) : '0'}
          </div>
          <div className="text-xs text-gray-600 dark:text-gray-400">Avg per Day</div>
        </div>
        <div className="bg-green-50 dark:bg-green-900/30 rounded-lg p-3">
          <div className="text-xl font-bold text-green-600 dark:text-green-400">{maxCommits}</div>
          <div className="text-xs text-gray-600 dark:text-gray-400">Most in a Day</div>
        </div>
      </div>

      <details className="mt-4">
        <summary className="cursor-pointer text-sm text-blue-600 dark:text-blue-400 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 rounded">
          Activity data table
        </summary>
        <div className="mt-2 overflow-x-auto max-h-48 overflow-y-auto">
          <table className="min-w-full text-sm text-left">
            <caption className="sr-only">Daily contribution counts for the last 30 days</caption>
            <thead>
              <tr className="border-b border-gray-200 dark:border-gray-700">
                <th scope="col" className="py-2 pr-4 font-semibold">Date</th>
                <th scope="col" className="py-2 font-semibold">Contributions</th>
              </tr>
            </thead>
            <tbody>
              {chartData.map((row) => (
                <tr key={row.fullDate} className="border-b border-gray-100 dark:border-gray-800">
                  <td className="py-2 pr-4">{row.fullDate}</td>
                  <td className="py-2">{row.commits}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </div>
  );
}
