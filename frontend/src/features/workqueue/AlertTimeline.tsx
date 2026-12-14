import { EmptyState } from '../../components/PageStates';
import { fmt } from '../../types/domain';
import {
  historyOriginLabel,
  sortHistoryOldestFirst,
  type WorkQueueHistoryEvent,
} from './workQueue';

// Migrated from the US-05A demo timeline; fed by the merged alert and ticket history (US-05).
interface AlertTimelineProps {
  history?: WorkQueueHistoryEvent[];
}

export default function AlertTimeline({ history }: AlertTimelineProps) {
  const oldestFirst = sortHistoryOldestFirst(history);

  if (oldestFirst.length === 0) {
    return (
      <EmptyState
        title="Nog geen statusgeschiedenis"
        description="Voor deze melding en het gekoppelde ticket is nog geen historie vastgelegd."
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
            {fmt(event.at)} · {event.actor} · {historyOriginLabel(event.origin)}
          </small>
        </div>
      ))}
    </div>
  );
}
