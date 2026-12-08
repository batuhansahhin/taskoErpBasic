import { createContext, useContext, useState, useEffect, useCallback } from 'react';
import { UsersClient, LoginRequest, RegisterRequest } from '../../web-api-client';
import { http } from '../../shared/api/httpClient';

const AuthContext = createContext(null);

const client = new UsersClient();

async function loadStaffMe() {
  try {
    return await http('/api/Staff/me');
  } catch {
    return { email: '', roles: [] };
  }
}

export function AuthProvider({ children }) {
  const [isAuthenticated, setIsAuthenticated] = useState(false);
  const [isLoading, setIsLoading] = useState(true);
  const [roles, setRoles] = useState([]);
  const [email, setEmail] = useState('');

  const refreshMe = useCallback(async () => {
    const me = await loadStaffMe();
    setRoles(Array.isArray(me?.roles) ? me.roles : []);
    setEmail(me?.email || '');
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

  const login = (userEmail, password) =>
    client.login(true, undefined, new LoginRequest({ email: userEmail, password }))
      .then(async () => {
        setIsAuthenticated(true);
        await refreshMe();
      });

  const register = (userEmail, password) =>
    client.register(new RegisterRequest({ email: userEmail, password }));

  const logout = () =>
    client.logout({})
      .then(() => {
        setIsAuthenticated(false);
        setRoles([]);
        setEmail('');
      });

  const hasRole = (role) => roles.includes(role);
  const isAdmin = roles.includes('Administrator');
  const canAccess = (allowed) => {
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

export const useAuth = () => useContext(AuthContext);
