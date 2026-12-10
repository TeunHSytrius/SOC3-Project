import { Badge, Button, PageHeader, Panel } from '../../components/Ui';
import { fmt } from '../../types/domain';
import AlertTimeline from './AlertTimeline';
import {
  investigationStatusLabel,
  priorityKind,
  priorityLabel,
  responsibleLabel,
  statusKind,
  statusLabel,
  ticketStatusLabel,
  type WorkQueueDetail,
} from './workQueue';

interface WorkQueueDetailsProps {
  detail: WorkQueueDetail;
  onBack: () => void;
}

// Missing values are shown as missing, never filled in (US-05A).
function Value({ value }: { value: string | null | undefined }) {
  return value ? <>{value}</> : <span className="workqueue-missing">Nog niet beschikbaar</span>;
}

export default function WorkQueueDetails({ detail, onBack }: WorkQueueDetailsProps) {
  const { item } = detail;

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
          <p>
            <Value value={detail.description} />
          </p>
          <dl>
            <dt>Bron</dt>
            <dd>
              <Value value={item.source} />
            </dd>
            <dt>Ontvangen</dt>
            <dd>{fmt(item.receivedAt)}</dd>
            <dt>Opgetreden bij de bron</dt>
            <dd>
              <Value value={detail.occurredAt && fmt(detail.occurredAt)} />
            </dd>
            <dt>Bron-IP</dt>
            <dd>
              {/* Comes from the normalized payload (US-02); no column of its own. */}
              <Value value={null} />
            </dd>
            <dt>Classificatie</dt>
            <dd>
              <Value value={detail.classification} />
            </dd>
            <dt>Verantwoordelijke</dt>
            <dd>
              <Value
                value={
                  item.ownerName && `${item.ownerName} (${responsibleLabel(item.responsibleFor)})`
                }
              />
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
              <Value
                value={
                  item.ticketNumber &&
                  [item.ticketNumber, ticketStatusLabel(item.ticketStatus)]
                    .filter(Boolean)
                    .join(' · ')
                }
              />
            </dd>
            <dt>Onderzoek</dt>
            <dd>
              <Value value={investigationStatusLabel(item.investigationStatus)} />
            </dd>
          </dl>
        </div>
      </Panel>
      <Panel title="Statusgeschiedenis">
        <AlertTimeline history={detail.history} />
      </Panel>
    </div>
  );
}
