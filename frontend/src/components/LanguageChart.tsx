import { PieChart, Pie, Cell, ResponsiveContainer, Tooltip } from 'recharts';

interface LanguageData {
  language: string;
  bytes: number;
  percentage: number;
}

interface Props {
  data: LanguageData[];
}

const LANGUAGE_COLORS: Record<string, string> = {
  JavaScript: '#f1e05a',
  TypeScript: '#3178c6',
  Python: '#3572A5',
  Java: '#b07219',
  'C#': '#178600',
  'C++': '#f34b7d',
  Go: '#00ADD8',
  Rust: '#dea584',
  Ruby: '#701516',
  PHP: '#4F5D95',
  Swift: '#F05138',
  Kotlin: '#A97BFF',
  Dart: '#00B4AB',
  HTML: '#e34c26',
  CSS: '#563d7c',
  Shell: '#89e051',
  Dockerfile: '#384d54',
};

const getColor = (language: string, index: number): string => {
  return LANGUAGE_COLORS[language] || `hsl(${index * 137.5}, 70%, 60%)`;
};

export function LanguageChart({ data }: Props) {
  const chartData = data.slice(0, 8).map((lang, index) => ({
    name: lang.language,
    value: lang.percentage,
    bytes: lang.bytes,
    color: getColor(lang.language, index),
  }));

  const summary = chartData.map((l) => `${l.name} ${l.value.toFixed(1)}%`).join(', ');

  const CustomTooltip = ({ active, payload }: any) => {
    if (active && payload && payload.length) {
      return (
        <div className="bg-white dark:bg-gray-800 p-3 rounded-lg shadow-lg border border-gray-200 dark:border-gray-700">
          <p className="font-semibold text-gray-800 dark:text-gray-100">{payload[0].name}</p>
          <p className="text-sm text-gray-600 dark:text-gray-300">{payload[0].value.toFixed(2)}%</p>
          <p className="text-xs text-gray-500 dark:text-gray-400">
            {(payload[0].payload.bytes / 1024).toFixed(0)} KB
          </p>
        </div>
      );
    }
    return null;
  };

  return (
    <div>
      <div
        role="img"
        aria-label={`Language distribution pie chart: ${summary}`}
        className="outline-none focus-visible:ring-2 focus-visible:ring-blue-500 rounded-lg"
        tabIndex={0}
      >
        <ResponsiveContainer width="100%" height={300}>
          <PieChart>
            <Pie
              data={chartData}
              cx="50%"
              cy="50%"
              labelLine={false}
              outerRadius={100}
              fill="#8884d8"
              dataKey="value"
              isAnimationActive={false}
            >
              {chartData.map((entry, index) => (
                <Cell key={`cell-${index}`} fill={entry.color} />
              ))}
            </Pie>
            <Tooltip content={<CustomTooltip />} />
          </PieChart>
        </ResponsiveContainer>
      </div>

      <div className="mt-4 grid grid-cols-2 gap-2" aria-hidden="true">
        {chartData.map((lang, index) => (
          <div key={index} className="flex items-center gap-2">
            <div className="w-3 h-3 rounded-full" style={{ backgroundColor: lang.color }} />
            <span className="text-sm text-gray-700 dark:text-gray-300">{lang.name}</span>
            <span className="text-xs text-gray-500 dark:text-gray-400 ml-auto">{lang.value.toFixed(1)}%</span>
          </div>
        ))}
      </div>

      <details className="mt-4">
        <summary className="cursor-pointer text-sm text-blue-600 dark:text-blue-400 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 rounded">
          Language data table
        </summary>
        <div className="mt-2 overflow-x-auto">
          <table className="min-w-full text-sm text-left">
            <caption className="sr-only">Bytes and percentage by programming language</caption>
            <thead>
              <tr className="border-b border-gray-200 dark:border-gray-700">
                <th scope="col" className="py-2 pr-4 font-semibold">Language</th>
                <th scope="col" className="py-2 pr-4 font-semibold">Percentage</th>
                <th scope="col" className="py-2 font-semibold">Bytes</th>
              </tr>
            </thead>
            <tbody>
              {data.map((row) => (
                <tr key={row.language} className="border-b border-gray-100 dark:border-gray-800">
                  <td className="py-2 pr-4">{row.language}</td>
                  <td className="py-2 pr-4">{row.percentage.toFixed(2)}%</td>
                  <td className="py-2">{row.bytes.toLocaleString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </div>
  );
}
