import { Button, PageHeader, Panel } from '../../components/Ui';
import { EmptyState, ErrorState, LoadingState } from '../../components/PageStates';
import WorkQueueDetails from './WorkQueueDetails';
import { useWorkQueueDetail } from './useWorkQueue';
import { parseSelection } from './workQueue';

interface WorkQueueDetailViewProps {
  selected: string;
  onBack: () => void;
}

// Loads one record by customer and ID, independent of the list filters and paging.
// The backend enforces object authorization; unknown and unauthorized both give 404.
export default function WorkQueueDetailView({ selected, onBack }: WorkQueueDetailViewProps) {
  const selection = parseSelection(selected);
  const { state, retry } = useWorkQueueDetail(selection);

  if (state.status === 'ready') {
    return <WorkQueueDetails detail={state.data} onBack={onBack} />;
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
          <LoadingState label="Melding laden..." />
        )}
      </Panel>
    </div>
  );
}
