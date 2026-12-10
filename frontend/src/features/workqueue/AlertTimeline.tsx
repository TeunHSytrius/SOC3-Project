import { EmptyState } from '../../components/PageStates';
import { fmt } from '../../types/domain';
import { sortHistoryOldestFirst, type WorkQueueHistoryEvent } from './workQueue';

// Migrated from the US-05A demo timeline; now fed by Alert.History from the API.
interface AlertTimelineProps {
  history?: WorkQueueHistoryEvent[];
}

export default function AlertTimeline({ history }: AlertTimelineProps) {
  const oldestFirst = sortHistoryOldestFirst(history);

  if (oldestFirst.length === 0) {
    return (
      <EmptyState
        title="Nog geen statusgeschiedenis"
        description="Voor deze melding is nog geen historie vastgelegd."
      />
    );
  }

  // Divs with list roles keep the existing .timeline styles (which target divs) accessible.
  return (
    <div className="timeline" role="list">
      {oldestFirst.map((event, index) => (
        <div key={event.at + index} role="listitem">
          <span className="timeline-dot" aria-hidden="true" />
          <strong>{event.text}</strong>
          <small>
            {fmt(event.at)} · {event.actor}
          </small>
        </div>
      ))}
    </div>
  );
}
