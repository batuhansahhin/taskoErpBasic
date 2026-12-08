import React, { Component } from 'react';
import { Navigate, useLocation } from 'react-router-dom';
import { AppLayout } from './app/AppLayout';
import { AppRouter } from './app/router';
import { isB2BPath, isPanelPath, isStorefrontPath, panelPath, resolveSurface } from './app/surfaces';
import { AuthProvider } from './components/api-authorization/AuthContext';
import { ThemeProvider } from './components/ThemeContext';
import { StorefrontLayout } from './features/storefront/StorefrontLayout';
import { B2BLayout } from './features/b2b/B2BLayout';

function RootShell() {
  const { pathname } = useLocation();
  const surface = resolveSurface(window.location.hostname, pathname);

  if (surface === 'panel' && (pathname === '/' || (isStorefrontPath(pathname) && !isPanelPath(pathname)))) {
    return <Navigate to={panelPath()} replace />;
  }
  if (surface === 'storefront' && isPanelPath(pathname) && (window.location.hostname.toLowerCase().startsWith('shop.') || window.location.hostname.toLowerCase().startsWith('magaza.') || window.location.hostname.toLowerCase().startsWith('www.'))) {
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

export default class App extends Component {
  static displayName = App.name;

  render() {
    return (
      <ThemeProvider>
      <AuthProvider>
        <RootShell />
      </AuthProvider>
      </ThemeProvider>
    );
  }
}
