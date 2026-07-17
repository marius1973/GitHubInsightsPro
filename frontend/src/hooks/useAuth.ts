import { useQuery, useQueryClient } from '@tanstack/react-query';
import { api, getAccessToken, setAccessToken } from '../api/client';

export interface AuthUser {
  authenticated: boolean;
  login?: string;
  name?: string | null;
  avatarUrl?: string | null;
}

export function useAuth() {
  const queryClient = useQueryClient();
  const hasToken = !!getAccessToken();

  const query = useQuery({
    queryKey: ['auth', 'me', hasToken],
    queryFn: async () => {
      if (!getAccessToken()) return { authenticated: false } as AuthUser;
      const { data } = await api.get<AuthUser>('/auth/me');
      return data;
    },
    retry: false,
    staleTime: 5 * 60 * 1000,
  });

  const login = () => {
    window.location.href = `${api.defaults.baseURL}/auth/github`;
  };

  const logout = async () => {
    setAccessToken(null);
    try {
      await api.post('/auth/logout');
    } catch {
      /* ignore */
    }
    await queryClient.invalidateQueries({ queryKey: ['auth'] });
  };

  const completeLogin = (token: string) => {
    setAccessToken(token);
    void queryClient.invalidateQueries({ queryKey: ['auth'] });
  };

  return {
    user: query.data,
    isLoading: query.isLoading,
    isAuthenticated: !!query.data?.authenticated,
    login,
    logout,
    completeLogin,
  };
}
