import { FormEvent, useEffect, useRef, useState } from 'react';
import { Link, Outlet, useNavigate, useParams, useLocation } from 'react-router-dom';
import { ExportButton } from './ExportButton';
import { ThemeToggle } from './ThemeToggle';
import { useAuth } from '../hooks/useAuth';
import { API_BASE } from '../api/client';

export function AppShell() {
  const navigate = useNavigate();
  const location = useLocation();
  const params = useParams();
  const { user, isAuthenticated, login, logout } = useAuth();
  const exportRef = useRef<HTMLDivElement>(null);

  const isOrg = location.pathname.startsWith('/org/');
  const current = params.username || params.org || '';
  const mode: 'user' | 'org' = isOrg ? 'org' : 'user';
  const [searchInput, setSearchInput] = useState(current);

  useEffect(() => {
    setSearchInput(current);
  }, [current]);

  const handleSearch = (e: FormEvent) => {
    e.preventDefault();
    const q = searchInput.trim();
    if (!q) return;
    navigate(mode === 'user' ? `/user/${encodeURIComponent(q)}` : `/org/${encodeURIComponent(q)}`);
  };

  const exportName =
    mode === 'user' ? `github-insights-${current || 'profile'}.pdf` : `github-org-${current || 'org'}.pdf`;
  const exportTitle =
    mode === 'user' ? `GitHub Insights - @${current}` : `GitHub Organization - ${current}`;

  return (
    <div className="min-h-screen bg-gradient-to-br from-gray-50 to-gray-100 dark:from-gray-950 dark:to-gray-900 text-gray-900 dark:text-gray-100">
      <a
        href="#main-content"
        className="sr-only focus:not-sr-only focus:absolute focus:top-2 focus:left-2 focus:z-[100] focus:bg-blue-600 focus:text-white focus:px-3 focus:py-2 focus:rounded"
      >
        Skip to content
      </a>

      <header className="bg-white/90 dark:bg-gray-900/90 backdrop-blur shadow-sm border-b border-gray-200 dark:border-gray-800 sticky top-0 z-50">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-4">
          <div className="flex flex-col lg:flex-row items-center justify-between gap-4">
            <div className="flex items-center gap-3">
              <Link to="/" className="flex items-center gap-3 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 rounded-lg">
                <div className="bg-gradient-to-r from-blue-600 to-indigo-700 p-2 rounded-lg w-12 h-12" aria-hidden="true" />
                <div>
                  <h1 className="text-2xl font-bold text-gray-900 dark:text-gray-50">GitHub Insights Pro</h1>
                  <p className="text-sm text-gray-600 dark:text-gray-400">Analyze profiles and organizations</p>
                </div>
              </Link>
            </div>

            <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-3 w-full lg:w-auto">
              <div
                className="inline-flex rounded-lg border border-gray-200 dark:border-gray-700 bg-white dark:bg-gray-800 p-1"
                role="group"
                aria-label="Search mode"
              >
                <button
                  type="button"
                  aria-pressed={mode === 'user'}
                  onClick={() => {
                    if (current) navigate(`/user/${encodeURIComponent(current)}`);
                    else navigate('/');
                  }}
                  className={
                    'px-3 py-1.5 text-sm font-medium rounded-md transition ' +
                    (mode === 'user'
                      ? 'bg-blue-600 text-white shadow'
                      : 'text-gray-600 dark:text-gray-300 hover:bg-gray-100 dark:hover:bg-gray-700')
                  }
                >
                  User
                </button>
                <button
                  type="button"
                  aria-pressed={mode === 'org'}
                  onClick={() => {
                    if (current) navigate(`/org/${encodeURIComponent(current)}`);
                    else navigate('/');
                  }}
                  className={
                    'px-3 py-1.5 text-sm font-medium rounded-md transition ' +
                    (mode === 'org'
                      ? 'bg-emerald-600 text-white shadow'
                      : 'text-gray-600 dark:text-gray-300 hover:bg-gray-100 dark:hover:bg-gray-700')
                  }
                >
                  Organization
                </button>
              </div>

              <form onSubmit={handleSearch} className="flex gap-2 w-full sm:w-auto" role="search">
                <label htmlFor="github-search" className="sr-only">
                  {mode === 'user' ? 'GitHub username' : 'GitHub organization'}
                </label>
                <input
                  id="github-search"
                  type="text"
                  placeholder={mode === 'user' ? 'Enter GitHub username...' : 'Enter organization...'}
                  value={searchInput}
                  onChange={(e) => setSearchInput(e.target.value)}
                  className="flex-1 sm:w-56 px-4 py-2 rounded-lg outline-none transition border border-gray-300 dark:border-gray-700 bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 placeholder-gray-400 dark:placeholder-gray-500 focus:ring-2 focus:ring-blue-500 dark:focus:ring-blue-400 focus:border-transparent"
                />
                <button
                  type="submit"
                  className={
                    'px-6 py-2 rounded-lg font-medium text-white transition ' +
                    (mode === 'user'
                      ? 'bg-gradient-to-r from-blue-600 to-indigo-700 hover:from-blue-700 hover:to-indigo-800'
                      : 'bg-gradient-to-r from-emerald-600 to-teal-700 hover:from-emerald-700 hover:to-teal-800')
                  }
                >
                  Search
                </button>
              </form>

              <div className="flex gap-2 items-center">
                {isAuthenticated ? (
                  <button
                    type="button"
                    onClick={() => void logout()}
                    className="flex items-center gap-2 px-3 py-2 rounded-lg border border-gray-200 dark:border-gray-700 text-sm"
                    aria-label={`Signed in as ${user?.login}. Sign out`}
                  >
                    {user?.avatarUrl && (
                      <img src={user.avatarUrl} alt="" className="w-6 h-6 rounded-full" />
                    )}
                    <span className="hidden sm:inline">@{user?.login}</span>
                  </button>
                ) : (
                  <button
                    type="button"
                    onClick={login}
                    className="px-3 py-2 rounded-lg bg-gray-900 dark:bg-gray-100 text-white dark:text-gray-900 text-sm font-medium"
                  >
                    Sign in
                  </button>
                )}
                {current && (
                  <ExportButton getTarget={() => exportRef.current} filename={exportName} title={exportTitle} />
                )}
                <ThemeToggle />
              </div>
            </div>
          </div>
        </div>
      </header>

      <main id="main-content" className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
        <Outlet context={{ exportRef }} />
      </main>

      <footer className="bg-white dark:bg-gray-900 border-t border-gray-200 dark:border-gray-800 mt-12">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-6 text-center text-gray-600 dark:text-gray-400 text-sm">
          <p>
            Built by{' '}
            <a
              href="https://github.com/marius1973"
              className="text-blue-600 dark:text-blue-400 hover:underline font-medium"
            >
              Mario Manrique
            </a>
          </p>
          <p className="mt-1">
            API: <code className="text-xs">{API_BASE}</code>
          </p>
        </div>
      </footer>
    </div>
  );
}
