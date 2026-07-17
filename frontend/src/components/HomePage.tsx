import { FormEvent, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';

export function HomePage() {
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const { login, isAuthenticated } = useAuth();
  const [username, setUsername] = useState('torvalds');
  const authError = params.get('auth');

  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    const q = username.trim();
    if (q) navigate(`/user/${encodeURIComponent(q)}`);
  };

  const dismissAuthBanner = () => {
    params.delete('auth');
    setParams(params, { replace: true });
  };

  return (
    <div className="max-w-2xl mx-auto text-center space-y-8 py-8">
      <div>
        <h2 className="text-3xl sm:text-4xl font-bold text-gray-900 dark:text-gray-50 mb-3">
          Explore any GitHub profile
        </h2>
        <p className="text-gray-600 dark:text-gray-400">
          Real contribution heatmaps, language stats, shareable cards, and README widgets — powered by
          GraphQL.
        </p>
      </div>

      {authError && (
        <div
          role="alert"
          className="text-sm text-left text-amber-800 dark:text-amber-200 bg-amber-50 dark:bg-amber-900/30 rounded-lg p-4 space-y-2"
        >
          <div className="flex items-start justify-between gap-3">
            <p className="font-medium">
              {authError === 'oauth_not_configured'
                ? 'Sign-in with GitHub (OAuth) is optional and not configured yet.'
                : 'GitHub sign-in failed. Try again.'}
            </p>
            <button
              type="button"
              onClick={dismissAuthBanner}
              className="shrink-0 text-amber-700 dark:text-amber-300 hover:underline"
              aria-label="Dismiss"
            >
              Dismiss
            </button>
          </div>
          <p className="text-amber-700/90 dark:text-amber-300/90">
            For local review, set a server <code className="text-xs px-1 rounded bg-amber-100 dark:bg-amber-950">GITHUB_TOKEN</code> in{' '}
            <code className="text-xs px-1 rounded bg-amber-100 dark:bg-amber-950">.env</code> and recreate the backend.
            OAuth is only needed for per-user login.
          </p>
        </div>
      )}

      <form onSubmit={onSubmit} className="flex flex-col sm:flex-row gap-2 justify-center" role="search">
        <label htmlFor="home-search" className="sr-only">
          GitHub username
        </label>
        <input
          id="home-search"
          value={username}
          onChange={(e) => setUsername(e.target.value)}
          className="px-4 py-3 rounded-lg border border-gray-300 dark:border-gray-700 bg-white dark:bg-gray-800 w-full sm:w-72 focus:ring-2 focus:ring-blue-500 outline-none"
          placeholder="e.g. torvalds"
        />
        <button
          type="submit"
          className="px-6 py-3 rounded-lg bg-blue-600 text-white font-medium hover:bg-blue-700"
        >
          Open profile
        </button>
      </form>

      {!isAuthenticated && (
        <p className="text-sm text-gray-500 dark:text-gray-400">
          Optional:{' '}
          <button type="button" onClick={login} className="text-blue-600 dark:text-blue-400 underline">
            Sign in with GitHub
          </button>{' '}
          (needs OAuth App) for your own 5,000 req/hour quota.
        </p>
      )}

      <ul className="text-left text-sm text-gray-600 dark:text-gray-400 space-y-2 max-w-md mx-auto">
        <li>
          Shareable URLs like <code className="text-xs bg-gray-100 dark:bg-gray-800 px-1 rounded">/user/torvalds</code>
        </li>
        <li>README widgets and Open Graph preview cards</li>
        <li>Historical trends from PostgreSQL snapshots</li>
      </ul>
    </div>
  );
}
