import { createContext, useContext, useEffect, useState, type ReactNode } from 'react';
import { oneOf, readPreference, writePreference } from '../shared/storage/preferences';

export type ThemeMode = 'auto' | 'light' | 'dark';

type ThemeContextValue = {
  theme: ThemeMode;
  setTheme: (theme: ThemeMode) => void;
};

const preferenceName = 'theme';
const isThemeMode = oneOf<ThemeMode>('auto', 'light', 'dark');

function readStoredTheme(): ThemeMode {
  return readPreference(preferenceName, 'light', isThemeMode);
}

const ThemeContext = createContext<ThemeContextValue>({ theme: 'light', setTheme: () => undefined });

export function useTheme() {
  return useContext(ThemeContext);
}

export function ThemeProvider({ children }: { children: ReactNode }) {
  const [theme, setTheme] = useState<ThemeMode>(readStoredTheme);

  useEffect(() => {
    const resolved = theme === 'auto'
      ? (window.matchMedia?.('(prefers-color-scheme: dark)').matches ? 'dark' : 'light')
      : theme;

    if (theme === 'auto') {
      document.documentElement.removeAttribute('data-theme');
    } else {
      document.documentElement.setAttribute('data-theme', theme);
    }
    document.documentElement.setAttribute('data-coreui-theme', resolved);
    writePreference(preferenceName, theme);
  }, [theme]);

  return (
    <ThemeContext.Provider value={{ theme, setTheme }}>
      {children}
    </ThemeContext.Provider>
  );
}
