import { useMemo, useRef, useState, useEffect } from 'react';
import { useVirtualizer } from '@tanstack/react-virtual';
import { RepoCard } from './RepoCard';

export interface RepoItem {
  id: number;
  name: string;
  description: string;
  stargazersCount: number;
  forksCount: number;
  language: string;
  updatedAt: string;
  htmlUrl: string;
}

interface Props {
  repos: RepoItem[];
  /** Max height of the scroll container */
  maxHeight?: number;
}

function useColumnCount() {
  const [cols, setCols] = useState(() =>
    typeof window !== 'undefined' && window.matchMedia('(min-width: 768px)').matches ? 2 : 1
  );

  useEffect(() => {
    const mq = window.matchMedia('(min-width: 768px)');
    const onChange = () => setCols(mq.matches ? 2 : 1);
    onChange();
    mq.addEventListener('change', onChange);
    return () => mq.removeEventListener('change', onChange);
  }, []);

  return cols;
}

/**
 * Virtualized repo grid — only mounts visible rows so large profiles stay smooth.
 */
export function VirtualizedRepoList({ repos, maxHeight = 560 }: Props) {
  const parentRef = useRef<HTMLDivElement>(null);
  const columns = useColumnCount();

  const rows = useMemo(() => {
    const result: RepoItem[][] = [];
    for (let i = 0; i < repos.length; i += columns) {
      result.push(repos.slice(i, i + columns));
    }
    return result;
  }, [repos, columns]);

  const virtualizer = useVirtualizer({
    count: rows.length,
    getScrollElement: () => parentRef.current,
    estimateSize: () => 168,
    overscan: 4,
  });

  if (repos.length === 0) {
    return (
      <p className="text-gray-600 dark:text-gray-400 text-sm">
        No public repositories to display.
      </p>
    );
  }

  // Small lists: no virtualization overhead
  if (repos.length <= 6) {
    return (
      <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
        {repos.map((repo) => (
          <RepoCard key={repo.id} repo={repo} />
        ))}
      </div>
    );
  }

  return (
    <div>
      <p className="text-xs text-gray-500 dark:text-gray-400 mb-3">
        Showing {repos.length.toLocaleString()} repositories
      </p>
      <div
        ref={parentRef}
        className="overflow-auto rounded-lg border border-gray-100 dark:border-gray-700"
        style={{ maxHeight }}
        role="list"
        aria-label="Repositories"
      >
        <div
          style={{
            height: `${virtualizer.getTotalSize()}px`,
            width: '100%',
            position: 'relative',
          }}
        >
          {virtualizer.getVirtualItems().map((virtualRow) => {
            const row = rows[virtualRow.index];
            return (
              <div
                key={virtualRow.key}
                role="listitem"
                data-index={virtualRow.index}
                ref={virtualizer.measureElement}
                style={{
                  position: 'absolute',
                  top: 0,
                  left: 0,
                  width: '100%',
                  transform: `translateY(${virtualRow.start}px)`,
                }}
                className="px-1 py-2"
              >
                <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                  {row.map((repo) => (
                    <RepoCard key={repo.id} repo={repo} />
                  ))}
                </div>
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
}
