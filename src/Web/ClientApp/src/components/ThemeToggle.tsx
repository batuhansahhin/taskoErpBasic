import type { ReactNode } from 'react';
import { Laptop, Moon, Sun } from 'lucide-react';
import { type ThemeMode, useTheme } from './ThemeContext';

const icons: Record<ThemeMode, ReactNode> = {
  auto: <Laptop size={22} strokeWidth={2} />,
  light: <Sun size={22} strokeWidth={2} />,
  dark: <Moon size={22} strokeWidth={2} />,
};

const next: Record<ThemeMode, ThemeMode> = { auto: 'light', light: 'dark', dark: 'auto' };

export function ThemeToggle() {
  const { theme, setTheme } = useTheme();

  return (
    <button
      type="button"
      className="theme-toggle-btn"
      onClick={() => setTheme(next[theme])}
      aria-label={theme}
    >
      {icons[theme]}
    </button>
  );
}
