export type ThemeMode = 'light' | 'dark';

export interface UiState {
  theme: ThemeMode;
  sidebarCollapsed: boolean;
}

export const initialUiState: UiState = {
  theme: 'dark',
  sidebarCollapsed: false,
};

