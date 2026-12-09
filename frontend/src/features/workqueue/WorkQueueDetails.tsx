import { Badge, Button, PageHeader, Panel } from '../../components/Ui';
import { fmt } from '../../types/domain';
import {
  priorityKind,
  priorityLabel,
  statusKind,
  statusLabel,
  type WorkQueueItem,
} from './workQueue';

interface WorkQueueDetailsProps {
  item: WorkQueueItem;
  onBack: () => void;
}

function Value({ value }: { value: string | null }) {
  return value ? <>{value}</> : <span className="workqueue-missing">Nog niet beschikbaar</span>;
}

// Shows the list record. Full details and history follow from US-05.
export default function WorkQueueDetails({ item, onBack }: WorkQueueDetailsProps) {
  return (
    <div className="fragment">
      <PageHeader
        title={item.title ?? item.number}
        sub={`${item.number} · ${item.organizationName}`}
        action={<Button onClick={onBack}>Terug naar werkvoorraad</Button>}
      />
      <Panel title="Melding" sub={item.organizationName}>
        <div className="workqueue-detail">
          <div className="workqueue-detail-status">
            <Badge value={priorityLabel(item.priority)} kind={priorityKind(item.priority)} />
            <Badge value={statusLabel(item.status)} kind={statusKind(item.status)} />
          </div>
          <dl>
            <dt>Nummer</dt>
            <dd>{item.number}</dd>
            <dt>Bron</dt>
            <dd>
              <Value value={item.source} />
            </dd>
            <dt>Ontvangen</dt>
            <dd>{fmt(item.receivedAt)}</dd>
            <dt>Verantwoordelijke</dt>
            <dd>
              <Value value={item.ownerName} />
            </dd>
            <dt>Deadline</dt>
            <dd>
              <Value value={item.deadline && fmt(item.deadline)} />
            </dd>
            <dt>SLA-status</dt>
            <dd>
              <Value value={item.slaStatus} />
            </dd>
            <dt>Ticket</dt>
            <dd>
              <Value value={item.ticketId ? 'Gekoppeld' : null} />
            </dd>
          </dl>
        </div>
      </Panel>
    </div>
  );
}
