import { useEffect, useState } from 'react';
import { Button, PageHeader, Panel } from '../../components/Ui';
import { EmptyState, ErrorState, LoadingState } from '../../components/PageStates';
import WorkQueueDetails from './WorkQueueDetails';
import { useWorkQueueDetail } from './useWorkQueue';
import { SLOW_LOAD_MS, detailLoadingLabel, parseSelection } from './workQueue';

interface WorkQueueDetailViewProps {
  selected: string;
  mayAssign: (tenantId: string, scopeId: string) => boolean;
  refreshQueue: () => void;
  onBack: () => void;
}

// True once loading has taken longer than SLOW_LOAD_MS; resets when loading stops.
function useSlow(loading: boolean): boolean {
  const [slow, setSlow] = useState(false);

  useEffect(() => {
    if (!loading) {
      setSlow(false);
      return;
    }
    const timer = window.setTimeout(() => setSlow(true), SLOW_LOAD_MS);
    return () => window.clearTimeout(timer);
  }, [loading]);

  return slow;
}

// Loads one record by customer and ID, independent of the list filters and paging.
// The backend enforces object authorization; unknown and unauthorized both give 404.
export default function WorkQueueDetailView({
  selected,
  mayAssign,
  refreshQueue,
  onBack,
}: WorkQueueDetailViewProps) {
  const selection = parseSelection(selected);
  const { state, retry } = useWorkQueueDetail(selection);
  const slow = useSlow(Boolean(selection) && state.status === 'loading');

  if (state.status === 'ready') {
    return (
      <WorkQueueDetails
        detail={state.data}
        onBack={onBack}
        mayAssign={mayAssign(state.data.item.organizationId, state.data.item.scopeId)}
        onChanged={retry}
        onAssigned={() => {
          retry();
          refreshQueue();
        }}
      />
    );
  }

  const notFound = !selection || (state.status === 'error' && state.httpStatus === 404);

  return (
    <div className="fragment">
      <PageHeader title="Werkvoorraad" sub="Openstaande alerts en onderzoeken" />
      <Panel title="Melding">
        {notFound ? (
          <EmptyState
            title="Melding niet gevonden"
            description="Deze melding bestaat niet of je hebt er geen toegang toe."
          >
            <Button onClick={onBack}>Terug naar werkvoorraad</Button>
          </EmptyState>
        ) : state.status === 'error' ? (
          <ErrorState title="Melding niet geladen" description={state.message} onRetry={retry}>
            <Button onClick={onBack}>Terug naar werkvoorraad</Button>
          </ErrorState>
        ) : (
          <LoadingState label={detailLoadingLabel(slow)} />
        )}
      </Panel>
    </div>
  );
}
