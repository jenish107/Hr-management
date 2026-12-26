import { ErrorState } from '../../components/common/ErrorState';
import { SkeletonDashboard } from '../../components/common/Skeleton';
import { DashboardOverview } from '../../features/dashboard/components/DashboardOverview';
import { useHrApp } from '../../hooks/useHrApp';

export function DashboardPage() {
  const { dashboard } = useHrApp();

  if (dashboard.loading && !dashboard.summary) {
    return <SkeletonDashboard />;
  }

  if (dashboard.error) {
    return (
      <ErrorState
        title="Unable to load dashboard"
        message={dashboard.error}
        onRetry={() => void dashboard.refresh()}
        retryLabel="Retry"
      />
    );
  }

  if (!dashboard.summary) return null;

  return <DashboardOverview summary={dashboard.summary} />;
}

