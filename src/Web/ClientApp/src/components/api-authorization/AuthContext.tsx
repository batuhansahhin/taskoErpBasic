import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { LoginRequest, RegisterRequest, UsersClient } from '../../web-api-client';
import { http } from '../../shared/api/httpClient';

type StaffMe = {
  email: string;
  roles: string[];
};

export type AuthContextValue = {
  isAuthenticated: boolean;
  isLoading: boolean;
  login: (email: string, password: string) => Promise<void>;
  register: (email: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
  roles: string[];
  email: string;
  hasRole: (role: string) => boolean;
  isAdmin: boolean;
  canAccess: (allowed?: string[]) => boolean;
  refreshMe: () => Promise<void>;
};

const AuthContext = createContext<AuthContextValue | null>(null);

const client = new UsersClient();

async function loadStaffMe(): Promise<StaffMe> {
  try {
    const me = await http<Partial<StaffMe> | null>('/api/Staff/me');
    return { email: me?.email ?? '', roles: Array.isArray(me?.roles) ? me.roles : [] };
  } catch {
    return { email: '', roles: [] };
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [isAuthenticated, setIsAuthenticated] = useState(false);
  const [isLoading, setIsLoading] = useState(true);
  const [roles, setRoles] = useState<string[]>([]);
  const [email, setEmail] = useState('');

  const refreshMe = useCallback(async () => {
    const me = await loadStaffMe();
    setRoles(me.roles);
    setEmail(me.email);
  }, []);

  useEffect(() => {
    client.infoGET()
      .then(async () => {
        setIsAuthenticated(true);
        await refreshMe();
      })
      .catch(() => {
        setIsAuthenticated(false);
        setRoles([]);
        setEmail('');
      })
      .finally(() => setIsLoading(false));
  }, [refreshMe]);

  const login = async (userEmail: string, password: string) => {
    await client.login(true, undefined, new LoginRequest({ email: userEmail, password }));
    setIsAuthenticated(true);
    await refreshMe();
  };

  const register = async (userEmail: string, password: string) => {
    await client.register(new RegisterRequest({ email: userEmail, password }));
  };

  const logout = async () => {
    await client.logout({});
    setIsAuthenticated(false);
    setRoles([]);
    setEmail('');
  };

  const isAdmin = roles.includes('Administrator');
  const hasRole = (role: string) => roles.includes(role);
  const canAccess = (allowed?: string[]) => {
    if (!allowed || allowed.length === 0) return true;
    if (isAdmin) return true;
    return allowed.some(role => roles.includes(role));
  };

  return (
    <AuthContext.Provider value={{ isAuthenticated, isLoading, login, register, logout, roles, email, hasRole, isAdmin, canAccess, refreshMe }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const value = useContext(AuthContext);
  if (!value) throw new Error('useAuth, AuthProvider içinde kullanılmalı.');
  return value;
}
