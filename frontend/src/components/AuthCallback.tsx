import { useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';

export function AuthCallback() {
  const navigate = useNavigate();
  const { completeLogin } = useAuth();

  useEffect(() => {
    const hash = window.location.hash.replace(/^#/, '');
    const params = new URLSearchParams(hash);
    const token = params.get('token');
    if (token) {
      completeLogin(token);
      window.history.replaceState(null, '', window.location.pathname);
    }
    navigate('/', { replace: true });
  }, [completeLogin, navigate]);

  return (
    <div className="flex items-center justify-center min-h-[40vh]" role="status" aria-live="polite">
      <p className="text-gray-600 dark:text-gray-400">Completing GitHub sign-in…</p>
    </div>
  );
}
