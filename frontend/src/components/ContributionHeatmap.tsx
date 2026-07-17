interface ContributionDay {
  date: string;
  count: number;
  color?: string | null;
  weekday: number;
}

interface ContributionsData {
  totalContributions: number;
  days: ContributionDay[];
}

interface Props {
  data: ContributionsData;
}

const LEVEL_COLORS = [
  'bg-gray-100 dark:bg-gray-800',
  'bg-emerald-200 dark:bg-emerald-900',
  'bg-emerald-400 dark:bg-emerald-700',
  'bg-emerald-600 dark:bg-emerald-500',
  'bg-emerald-800 dark:bg-emerald-300',
];

function levelForCount(count: number, max: number): number {
  if (count <= 0) return 0;
  if (max <= 1) return 4;
  const ratio = count / max;
  if (ratio <= 0.25) return 1;
  if (ratio <= 0.5) return 2;
  if (ratio <= 0.75) return 3;
  return 4;
}

/** GitHub calendar weeks start on Sunday (weekday 0). */
function toWeeks(days: ContributionDay[]): ContributionDay[][] {
  if (days.length === 0) return [];

  const sorted = [...days].sort((a, b) => a.date.localeCompare(b.date));
  const weeks: ContributionDay[][] = [];
  let current: ContributionDay[] = [];

  for (const day of sorted) {
    if (current.length === 0 && day.weekday !== 0) {
      // Pad leading empty cells for the first partial week
      for (let i = 0; i < day.weekday; i++) {
        current.push({ date: '', count: -1, weekday: i });
      }
    }
    current.push(day);
    if (current.length === 7) {
      weeks.push(current);
      current = [];
    }
  }
  if (current.length > 0) {
    while (current.length < 7) {
      current.push({ date: '', count: -1, weekday: current.length });
    }
    weeks.push(current);
  }
  return weeks;
}

export function ContributionHeatmap({ data }: Props) {
  const days = data.days ?? [];
  if (days.length === 0) {
    return (
      <p className="text-sm text-gray-500 dark:text-gray-400">
        No contribution data available for the last year.
      </p>
    );
  }

  const max = Math.max(...days.map((d) => d.count), 1);
  const weeks = toWeeks(days);

  const monthLabels: { label: string; weekIndex: number }[] = [];
  let lastMonth = -1;
  weeks.forEach((week, weekIndex) => {
    const firstReal = week.find((d) => d.count >= 0 && d.date);
    if (!firstReal) return;
    const month = new Date(firstReal.date + 'T00:00:00').getMonth();
    if (month !== lastMonth) {
      monthLabels.push({
        label: new Date(firstReal.date + 'T00:00:00').toLocaleDateString('en-US', { month: 'short' }),
        weekIndex,
      });
      lastMonth = month;
    }
  });

  return (
    <div className="overflow-x-auto">
      <div
        className="inline-block min-w-max outline-none focus-visible:ring-2 focus-visible:ring-blue-500 rounded"
        role="img"
        aria-label={`Contribution heatmap: ${data.totalContributions.toLocaleString()} contributions in the last year`}
        tabIndex={0}
      >
        <div className="relative h-4 mb-1 ml-7 text-xs text-gray-500 dark:text-gray-400">
          {monthLabels.map((m) => (
            <span
              key={`${m.label}-${m.weekIndex}`}
              className="absolute"
              style={{ left: `${m.weekIndex * 14}px` }}
            >
              {m.label}
            </span>
          ))}
        </div>

        <div className="flex gap-1">
          <div className="flex flex-col justify-between pr-1 text-[10px] text-gray-500 dark:text-gray-400 h-[90px] py-[2px]">
            <span>Mon</span>
            <span>Wed</span>
            <span>Fri</span>
          </div>
          <div className="flex gap-[3px]">
            {weeks.map((week, wi) => (
              <div key={wi} className="flex flex-col gap-[3px]">
                {week.map((day, dayIndex) => {
                  if (day.count < 0 || !day.date) {
                    return <div key={`pad-${wi}-${dayIndex}`} className="w-[11px] h-[11px] rounded-sm bg-transparent" />;
                  }
                  const level = levelForCount(day.count, max);
                  const title = `${day.date}: ${day.count} contribution${day.count === 1 ? '' : 's'}`;
                  return (
                    <div
                      key={day.date}
                      title={title}
                      className={`w-[11px] h-[11px] rounded-sm ${LEVEL_COLORS[level]} transition-transform hover:scale-125`}
                      style={day.color && day.count > 0 ? { backgroundColor: day.color } : undefined}
                    />
                  );
                })}
              </div>
            ))}
          </div>
        </div>

        <div className="mt-4 flex flex-wrap items-center justify-between gap-3 text-sm">
          <p className="text-gray-700 dark:text-gray-300">
            <span className="font-semibold text-gray-900 dark:text-gray-100">
              {data.totalContributions.toLocaleString()}
            </span>{' '}
            contributions in the last year
          </p>
          <div className="flex items-center gap-1 text-xs text-gray-500 dark:text-gray-400" aria-hidden="true">
            <span>Less</span>
            {LEVEL_COLORS.map((c) => (
              <div key={c} className={`w-[11px] h-[11px] rounded-sm ${c}`} />
            ))}
            <span>More</span>
          </div>
        </div>
      </div>

      <details className="mt-4">
        <summary className="cursor-pointer text-sm text-blue-600 dark:text-blue-400 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 rounded">
          Contribution data table (days with activity)
        </summary>
        <div className="mt-2 overflow-x-auto max-h-48 overflow-y-auto">
          <table className="min-w-full text-sm text-left">
            <caption className="sr-only">Days with at least one contribution</caption>
            <thead>
              <tr className="border-b border-gray-200 dark:border-gray-700">
                <th scope="col" className="py-2 pr-4 font-semibold">Date</th>
                <th scope="col" className="py-2 font-semibold">Contributions</th>
              </tr>
            </thead>
            <tbody>
              {days
                .filter((d) => d.count > 0)
                .map((d) => (
                  <tr key={d.date} className="border-b border-gray-100 dark:border-gray-800">
                    <td className="py-2 pr-4">{d.date}</td>
                    <td className="py-2">{d.count}</td>
                  </tr>
                ))}
            </tbody>
          </table>
        </div>
      </details>
    </div>
  );
}
