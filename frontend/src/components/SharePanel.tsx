import { useState } from 'react';
import { API_BASE, API_ORIGIN } from '../api/client';

interface Props {
  username: string;
}

export function SharePanel({ username }: Props) {
  const [copied, setCopied] = useState<string | null>(null);
  const profileUrl = `${window.location.origin}/user/${username}`;
  const shareUrl = `${API_ORIGIN}/share/user/${username}`;
  const statsWidget = `${API_BASE}/widgets/user/${username}/stats.svg`;
  const langsWidget = `${API_BASE}/widgets/user/${username}/languages.svg?theme=dark`;
  const ogImage = `${API_BASE}/og/user/${username}.svg`;

  const readmeMd = `![${username} stats](${statsWidget})\n![${username} languages](${langsWidget})`;

  const copy = async (label: string, value: string) => {
    await navigator.clipboard.writeText(value);
    setCopied(label);
    window.setTimeout(() => setCopied(null), 2000);
  };

  return (
    <section
      aria-labelledby="share-heading"
      className="bg-white dark:bg-gray-800 p-6 rounded-xl shadow-lg border border-gray-100 dark:border-gray-700"
    >
      <h2 id="share-heading" className="text-xl font-bold text-gray-800 dark:text-gray-100 mb-2">
        Share & embed
      </h2>
      <p className="text-sm text-gray-600 dark:text-gray-400 mb-4">
        Shareable profile link, Open Graph preview, and README widgets.
      </p>

      <div className="space-y-3 text-sm">
        <CopyRow
          label="Profile URL"
          value={profileUrl}
          copied={copied === 'profile'}
          onCopy={() => copy('profile', profileUrl)}
        />
        <CopyRow
          label="Share link (OG meta)"
          value={shareUrl}
          copied={copied === 'share'}
          onCopy={() => copy('share', shareUrl)}
        />
        <CopyRow
          label="README markdown"
          value={readmeMd}
          copied={copied === 'readme'}
          onCopy={() => copy('readme', readmeMd)}
          multiline
        />
      </div>

      <div className="mt-4 flex flex-wrap gap-3">
        <a
          href={statsWidget}
          target="_blank"
          rel="noreferrer"
          className="text-blue-600 dark:text-blue-400 hover:underline text-sm"
        >
          Preview stats widget
        </a>
        <a
          href={ogImage}
          target="_blank"
          rel="noreferrer"
          className="text-blue-600 dark:text-blue-400 hover:underline text-sm"
        >
          Preview OG card
        </a>
      </div>
    </section>
  );
}

function CopyRow({
  label,
  value,
  onCopy,
  copied,
  multiline,
}: {
  label: string;
  value: string;
  onCopy: () => void;
  copied: boolean;
  multiline?: boolean;
}) {
  return (
    <div>
      <div className="flex items-center justify-between gap-2 mb-1">
        <span className="text-gray-700 dark:text-gray-300 font-medium">{label}</span>
        <button
          type="button"
          onClick={onCopy}
          className="px-2 py-1 rounded bg-gray-100 dark:bg-gray-700 text-xs font-medium hover:bg-gray-200 dark:hover:bg-gray-600"
        >
          {copied ? 'Copied' : 'Copy'}
        </button>
      </div>
      <pre
        className={
          'overflow-x-auto rounded-lg bg-gray-50 dark:bg-gray-900/50 p-2 text-xs text-gray-600 dark:text-gray-400 ' +
          (multiline ? 'whitespace-pre-wrap' : 'truncate')
        }
      >
        {value}
      </pre>
    </div>
  );
}
