import { EmptyState } from '../../components/PageStates';
import { fmt } from '../../types/domain';
import type { DemoAlertHistoryEvent } from './demoAlerts';

interface DemoAlertTimelineProps {
  history?: DemoAlertHistoryEvent[];
}

export default function DemoAlertTimeline({ history = [] }: DemoAlertTimelineProps) {
  if (history.length === 0) {
    return (
      <EmptyState
        title="Nog geen statusgeschiedenis"
        description="Voor deze voorbeeldmelding is geen historie beschikbaar."
      />
    );
  }

  const oldestFirst = [...history].sort(
    (a, b) => new Date(a.at).getTime() - new Date(b.at).getTime(),
  );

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
