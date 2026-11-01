import { Injectable, effect, signal } from '@angular/core';

export type ThemeMode = 'light' | 'dark';
const STORAGE_KEY = 'hrms-theme';

/** Light/dark theme. Follows the operating system until the user picks one. */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  readonly mode = signal<ThemeMode>(initialMode());

  constructor() {
    effect(() => {
      const root = document.documentElement;
      root.style.colorScheme = this.mode();
      root.classList.toggle('dark-theme', this.mode() === 'dark');
    });
  }

  toggle(): void {
    this.mode.update((mode) => (mode === 'dark' ? 'light' : 'dark'));
    localStorage.setItem(STORAGE_KEY, this.mode());
  }
}

function initialMode(): ThemeMode {
  const saved = typeof localStorage === 'undefined' ? null : localStorage.getItem(STORAGE_KEY);
  if (saved === 'light' || saved === 'dark') {
    return saved;
  }
  return typeof matchMedia === 'function' && matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
}
