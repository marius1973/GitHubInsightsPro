import { useEffect, useState } from 'react';
import { ApiErrorBody } from '../api/client';

interface Props {
  title?: string;
  status?: number;
  body: ApiErrorBody;
  entityLabel: string;
  entityName: string;
  onRetry?: () => void;
  onSignIn?: () => void;
}

function formatCountdown(totalSeconds: number): string {
  const s = Math.max(0, totalSeconds);
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  const sec = s % 60;
  if (h > 0) return `${h}h ${m}m ${sec}s`;
  if (m > 0) return `${m}m ${sec}s`;
  return `${sec}s`;
}

export function ApiErrorState({
  title,
  status,
  body,
  entityLabel,
  entityName,
  onRetry,
  onSignIn,
}: Props) {
  const code = body.code;
  const isRateLimit = status === 429 || code === 'rate_limit';
  const isNotFound = status === 404 || code === 'not_found';
  const isAuth = status === 401 || status === 503 || code === 'auth_required' || code === 'unauthorized';

  const initialSeconds =
    body.secondsUntilReset ??
    (body.resetUnix ? Math.max(0, body.resetUnix - Math.floor(Date.now() / 1000)) : null);

  const [secondsLeft, setSecondsLeft] = useState<number | null>(initialSeconds);

  useEffect(() => {
    setSecondsLeft(initialSeconds);
  }, [initialSeconds]);

  useEffect(() => {
    if (secondsLeft === null || secondsLeft <= 0) return;
    const id = window.setInterval(() => {
      setSecondsLeft((prev) => (prev === null ? null : Math.max(0, prev - 1)));
    }, 1000);
    return () => window.clearInterval(id);
  }, [secondsLeft === null || (secondsLeft !== null && secondsLeft > 0)]);

  let heading = title;
  if (!heading) {
    if (isRateLimit) heading = 'Rate limit exceeded';
    else if (isNotFound) heading = `${entityLabel} not found`;
    else if (isAuth) heading = 'GitHub authentication required';
    else heading = 'Something went wrong';
  }

  let message = body.message || body.error;
  if (!message) {
    if (isNotFound) message = `The GitHub ${entityLabel.toLowerCase()} "${entityName}" does not exist or is private.`;
    else if (isAuth)
      message =
        'Set GITHUB_TOKEN in .env (real PAT, not the placeholder) and recreate the backend, or Sign in if OAuth is configured.';
    else message = 'Please try again.';
  }

  const showServerTokenHint =
    isAuth &&
    (body.error?.includes('GITHUB_TOKEN') ||
      body.error?.includes('placeholder') ||
      body.error?.includes('invalid or missing'));

  return (
    <div
      role="alert"
      className="bg-white dark:bg-gray-800 p-8 rounded-lg shadow-lg max-w-lg mx-auto text-center border border-gray-100 dark:border-gray-700"
    >
      <h2 className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-2">{heading}</h2>
      <p className="text-gray-600 dark:text-gray-400 mb-4">{message}</p>

      {showServerTokenHint && (
        <ol className="text-left text-sm text-gray-600 dark:text-gray-400 mb-4 space-y-1 list-decimal list-inside">
          <li>
            Edit <code className="text-xs bg-gray-100 dark:bg-gray-900 px-1 rounded">.env</code>: set{' '}
            <code className="text-xs bg-gray-100 dark:bg-gray-900 px-1 rounded">GITHUB_TOKEN=ghp_...</code>
          </li>
          <li>
            Run{' '}
            <code className="text-xs bg-gray-100 dark:bg-gray-900 px-1 rounded">
              docker compose up -d --force-recreate backend
            </code>
          </li>
          <li>Click Retry</li>
        </ol>
      )}

      {isRateLimit && secondsLeft !== null && (
        <p className="text-sm font-medium text-amber-700 dark:text-amber-300 mb-4" aria-live="polite">
          Resets in <span className="tabular-nums">{formatCountdown(secondsLeft)}</span>
          {body.resetAt ? (
            <span className="block text-xs text-gray-500 dark:text-gray-400 mt-1">
              ({new Date(body.resetAt).toLocaleString()})
            </span>
          ) : null}
        </p>
      )}

      <div className="flex flex-wrap gap-2 justify-center">
        {isAuth && onSignIn && (
          <button
            type="button"
            onClick={onSignIn}
            className="px-4 py-2 rounded-lg bg-gray-900 dark:bg-gray-100 text-white dark:text-gray-900 text-sm font-medium"
          >
            Sign in with GitHub
          </button>
        )}
        {onRetry && (
          <button
            type="button"
            onClick={onRetry}
            disabled={isRateLimit && secondsLeft !== null && secondsLeft > 0}
            className="px-4 py-2 rounded-lg bg-blue-600 text-white text-sm font-medium disabled:opacity-50"
          >
            Retry
          </button>
        )}
      </div>
    </div>
  );
}
