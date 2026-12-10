import { Button, Panel } from '../../components/Ui';
import { ErrorState, LoadingState } from '../../components/PageStates';
import type { State } from '../../types/soc';
import type { Navigate } from '../../types/workspace';
import WorkQueueTable from './WorkQueueTable';
import { useWorkQueue } from './useWorkQueue';
import { DEFAULT_WORK_QUEUE_FILTERS, selectionKey } from './workQueue';
import './WorkQueue.css';

interface WorkQueueDashboardProps {
  state: Pick<State, 'org'>;
  navigate: Navigate;
}

export default function WorkQueueDashboard({ state, navigate }: WorkQueueDashboardProps) {
  const { state: queue, retry } = useWorkQueue(
    { ...DEFAULT_WORK_QUEUE_FILTERS, organizationId: state.org },
    1,
    5,
  );

  return (
    <section className="workqueue-dashboard" aria-label="Werkvoorraad">
      <Panel
        title="Werkvoorraad"
        sub={
          queue.status === 'ready'
            ? `${queue.data.totalCount} openstaand · eerstvolgende op volgorde van binnenkomst`
            : undefined
        }
        action={<Button onClick={() => navigate('alerts')}>Hele werkvoorraad</Button>}
      >
        {queue.status === 'error' ? (
          <ErrorState
            title="Werkvoorraad niet geladen"
            description={queue.message}
            onRetry={retry}
          />
        ) : queue.status !== 'ready' ? (
          <LoadingState label="Werkvoorraad laden..." />
        ) : (
          <WorkQueueTable
            items={queue.data.items}
            onOpen={(item) => navigate('alerts', selectionKey(item))}
          />
        )}
      </Panel>
    </section>
  );
}
