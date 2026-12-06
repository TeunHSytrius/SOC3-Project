import { EmptyState } from '../../components/PageStates';
import { fmt } from '../../types/domain';
import { sortHistoryOldestFirst } from './demoAlertDetailUtils';
import type { DemoAlertHistoryEvent } from './demoAlerts';

interface DemoAlertTimelineProps {
  history?: DemoAlertHistoryEvent[];
}

export default function DemoAlertTimeline({ history }: DemoAlertTimelineProps) {
  const oldestFirst = sortHistoryOldestFirst(history);

  if (oldestFirst.length === 0) {
    return (
      <EmptyState
        title="Nog geen statusgeschiedenis"
        description="Voor deze voorbeeldmelding is geen historie beschikbaar."
      />
    );
  }

  // Divs with list roles keep the existing .timeline styles (which target divs) accessible.
  return (
    <div className="timeline" role="list">
      {oldestFirst.map((event) => (
        <div key={event.at + event.text} role="listitem">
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
