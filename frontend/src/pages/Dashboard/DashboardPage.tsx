import { Button } from '../../components/common/Button';
import { DashboardOverview } from '../../features/dashboard/components/DashboardOverview';
import { useHrApp } from '../../hooks/useHrApp';

export function DashboardPage() {
  const { dashboard } = useHrApp();

  if (dashboard.loading && !dashboard.summary) {
    return <div className="state-box">Loading workforce analytics...</div>;
  }

  if (dashboard.error) {
    return (
      <div className="state-box state-box--error">
        <p>{dashboard.error}</p>
        <Button onClick={() => void dashboard.refresh()}>Retry</Button>
      </div>
    );
  }

  if (!dashboard.summary) return null;

  return <DashboardOverview summary={dashboard.summary} />;
}

