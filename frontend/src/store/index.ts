import { initialUiState, type UiState } from './slices/uiSlice';

export const appStore: { ui: UiState } = {
  ui: { ...initialUiState },
};

export type { UiState };

