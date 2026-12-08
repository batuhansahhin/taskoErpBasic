import { Navigate, useLocation } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { useAuth } from './AuthContext';

export function ProtectedRoute({ children }) {
  const { isAuthenticated, isLoading } = useAuth();
  const location = useLocation();

  if (isLoading) return null;
  if (!isAuthenticated) return <Navigate to={panelPath('/login')} state={{ returnUrl: location.pathname }} replace />;
  return children;
}
