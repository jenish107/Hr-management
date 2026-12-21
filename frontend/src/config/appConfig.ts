import { env } from './env';

export const appConfig = {
  appName: env.appName,
  subtitle: 'Workforce operations, departments, attendance & leave workflows',
  apiHint: env.apiBaseUrl || 'localhost:5065',
  defaultLocation: 'Headquarters',
  defaultCurrency: 'USD',
} as const;

