import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import * as authApi from '../../features/auth/api/authApi';

export type AuthContextValue = {
  isAuthenticated: boolean;
  isLoading: boolean;
  login: (email: string, password: string) => Promise<boolean>;
  mustChangePassword: boolean;
  logout: () => Promise<void>;
  roles: string[];
  email: string;
  hasRole: (role: string) => boolean;
  isAdmin: boolean;
  canAccess: (allowed?: string[]) => boolean;
  refreshMe: () => Promise<authApi.StaffMe>;
};

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [isAuthenticated, setIsAuthenticated] = useState(false);
  const [isLoading, setIsLoading] = useState(true);
  const [roles, setRoles] = useState<string[]>([]);
  const [email, setEmail] = useState('');
  const [mustChangePassword, setMustChangePassword] = useState(false);

  const refreshMe = useCallback(async () => {
    const me = await authApi.getStaffMe();
    setRoles(me.roles);
    setEmail(me.email);
    setMustChangePassword(me.mustChangePassword);
    return me;
  }, []);

  useEffect(() => {
    authApi.getUserInfo()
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

  /** Girer; parola değiştirilmesi gerekiyorsa true döner. */
  const login = async (userEmail: string, password: string) => {
    await authApi.login(userEmail, password);
    setIsAuthenticated(true);
    const me = await refreshMe();
    return me.mustChangePassword;
  };

  const logout = async () => {
    await authApi.logout();
    setIsAuthenticated(false);
    setRoles([]);
    setEmail('');
    setMustChangePassword(false);
  };

  const isAdmin = roles.includes('Administrator');
  const hasRole = (role: string) => roles.includes(role);
  const canAccess = (allowed?: string[]) => {
    if (!allowed || allowed.length === 0) return true;
    if (isAdmin) return true;
    return allowed.some(role => roles.includes(role));
  };

  return (
    <AuthContext.Provider value={{ isAuthenticated, isLoading, login, mustChangePassword, logout, roles, email, hasRole, isAdmin, canAccess, refreshMe }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const value = useContext(AuthContext);
  if (!value) throw new Error('useAuth, AuthProvider içinde kullanılmalı.');
  return value;
}
