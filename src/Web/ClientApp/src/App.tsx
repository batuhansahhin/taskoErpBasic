import { Navigate, useLocation } from 'react-router-dom';
import { AppLayout } from './app/AppLayout';
import { AppRouter } from './app/router';
import { isB2BPath, isPanelPath, isStorefrontPath, panelPath, resolveSurface } from './app/surfaces';
import { AuthProvider } from './components/api-authorization/AuthContext';
import { ThemeProvider } from './components/ThemeContext';
import { UiPreferencesProvider } from './components/UiPreferencesContext';
import { StorefrontLayout } from './features/storefront/StorefrontLayout';
import { B2BLayout } from './features/b2b/B2BLayout';

const storefrontHostPrefixes = ['shop.', 'magaza.', 'www.'];

function RootShell() {
  const { pathname } = useLocation();
  const hostname = window.location.hostname.toLowerCase();
  const surface = resolveSurface(hostname, pathname);

  if (surface === 'panel' && (pathname === '/' || (isStorefrontPath(pathname) && !isPanelPath(pathname)))) {
    return <Navigate to={panelPath()} replace />;
  }
  if (surface === 'storefront' && isPanelPath(pathname) && storefrontHostPrefixes.some(prefix => hostname.startsWith(prefix))) {
    return <Navigate to="/" replace />;
  }

  if (surface === 'b2b' || isB2BPath(pathname)) {
    return (
      <B2BLayout>
        <AppRouter />
      </B2BLayout>
    );
  }
  if (surface === 'storefront' || isStorefrontPath(pathname)) {
    return (
      <StorefrontLayout>
        <AppRouter />
      </StorefrontLayout>
    );
  }

  return (
    <AppLayout>
      <AppRouter />
    </AppLayout>
  );
}

export default function App() {
  return (
    <ThemeProvider>
      <UiPreferencesProvider>
        <AuthProvider>
          <RootShell />
        </AuthProvider>
      </UiPreferencesProvider>
    </ThemeProvider>
  );
}
