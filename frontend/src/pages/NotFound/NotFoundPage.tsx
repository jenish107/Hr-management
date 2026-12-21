import { Link } from 'react-router-dom';
import { Button } from '../../components/common/Button';

export function NotFoundPage() {
  return (
    <div className="state-box">
      <h2>Page Not Found</h2>
      <p className="muted-text">The page you requested does not exist.</p>
      <Link to="/dashboard">
        <Button>Back to Dashboard</Button>
      </Link>
    </div>
  );
}

