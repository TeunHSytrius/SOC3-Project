import { Badge, Button, PageHeader, Panel } from '../../components/Ui';
import { fmt } from '../../types/domain';
import AlertTimeline from './AlertTimeline';
import ClassificationPanel from './ClassificationPanel';
import ExecutionPanel from './ExecutionPanel';
import { optionLabel, outcomes, showsClassification } from './classification';
import { showsExecution } from './execution';
import { SlaIndicator } from '../shared/SlaIndicator';
import TicketAssignmentForm from './TicketAssignmentForm';
import {
  investigationStatusLabel,
  ocsfFieldLabel,
  ocsfTimestamp,
  priorityKind,
  priorityLabel,
  responsibleLabel,
  statusKind,
  statusLabel,
  ticketStatusLabel,
  type WorkQueueDetail,
  type WorkQueueTicketDetail,
} from './workQueue';

interface WorkQueueDetailsProps {
  detail: WorkQueueDetail;
  onBack: () => void;
  mayAssign: boolean;
  onAssigned: () => void;
  onChanged: () => void;
}

// Missing values are shown as missing, never filled in (US-05A).
function Value({ value }: { value: string | null | undefined }) {
  return value ? <>{value}</> : <span className="workqueue-missing">Nog niet beschikbaar</span>;
}

function ocsfValue(path: string, value: string): string {
  const timestamp = ocsfTimestamp(path, value);
  return timestamp ? fmt(timestamp) : value;
}

function TicketPanel({ ticket }: { ticket: WorkQueueTicketDetail }) {
  return (
    <Panel title="Ticket" sub={ticket.number}>
      <div className="workqueue-detail">
        <div className="workqueue-detail-status">
          <Badge value={priorityLabel(ticket.priority)} kind={priorityKind(ticket.priority)} />
          <Badge value={ticketStatusLabel(ticket.status) ?? ticket.status} />
        </div>
        <dl>
          <dt>Titel</dt>
          <dd>
            <Value value={ticket.title} />
          </dd>
          <dt>Eigenaar</dt>
          <dd>
            <Value value={ticket.ownerName} />
          </dd>
          <dt>Deadline</dt>
          <dd>
            <Value value={ticket.deadline && fmt(ticket.deadline)} />
          </dd>
          <dt>Onderzoek</dt>
          <dd>
            <Value value={investigationStatusLabel(ticket.investigationStatus)} />
          </dd>
        </dl>
      </div>
    </Panel>
  );
}

function OriginalPanel({ detail }: { detail: WorkQueueDetail }) {
  return (
    <Panel title="Originele gegevens" sub="Zoals ontvangen van de bron">
      <div className="workqueue-detail">
        {detail.ocsfFields ? (
          detail.ocsfFields.length > 0 ? (
            <dl aria-label="OCSF-velden">
              {detail.ocsfFields.map((field) => (
                <div key={field.path} className="workqueue-detail-row">
                  <dt title={field.path}>{ocsfFieldLabel(field.path)}</dt>
                  <dd>{ocsfValue(field.path, field.value)}</dd>
                </div>
              ))}
            </dl>
          ) : (
            <p className="workqueue-missing">Geen bekende OCSF-velden aanwezig</p>
          )
        ) : (
          <p className="workqueue-missing">Nog niet genormaliseerd</p>
        )}
        {detail.original ? (
          <details className="workqueue-original">
            <summary>Originele melding tonen</summary>
            {detail.originalTruncated && (
              <p role="note" className="workqueue-missing">
                Ingekort: alleen de eerste 64 KB wordt getoond.
              </p>
            )}
            {/* Rendered as text: React escapes the payload, so nothing in it is executed. */}
            <pre>{detail.original}</pre>
          </details>
        ) : (
          <p className="workqueue-missing">Geen originele melding opgeslagen</p>
        )}
      </div>
    </Panel>
  );
}

export default function WorkQueueDetails({
  detail,
  onBack,
  mayAssign,
  onAssigned,
  onChanged,
}: WorkQueueDetailsProps) {
  const { item } = detail;

  return (
    <div className="fragment">
      <PageHeader
        title={item.title ?? item.ticketNumber ?? item.number}
        sub={`${item.number} · ${item.organizationName}`}
        action={<Button onClick={onBack}>Terug naar werkvoorraad</Button>}
      />
      {!detail.restricted && (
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
                {/* OCSF src_endpoint.ip from the normalized payload (US-02). */}
                <Value value={detail.sourceIp} />
              </dd>
              <dt>Classificatie</dt>
              <dd>
                <Value value={optionLabel(outcomes, detail.classification)} />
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
              {!detail.sla && (
                <>
                  <dt>SLA-status</dt>
                  <dd>
                    <Value value={item.slaStatus} />
                  </dd>
                </>
              )}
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
      )}
      {detail.ticket && <TicketPanel ticket={detail.ticket} />}
      {showsClassification(detail) && (
        <ClassificationPanel
          organizationId={item.organizationId}
          alertId={item.id}
          onChanged={onChanged}
          onHandedOver={onBack}
        />
      )}
      {showsExecution(detail) && (
        <ExecutionPanel
          organizationId={item.organizationId}
          alertId={item.id}
          onHandedOff={onBack}
        />
      )}
      {detail.sla && (
        <Panel title="SLA">
          <SlaIndicator data={detail.sla} />
        </Panel>
      )}
      {mayAssign && detail.ticket && (
        <TicketAssignmentForm
          key={item.id}
          route={`workqueue/${item.organizationId}/${item.id}/assignment`}
          onAssigned={onAssigned}
        />
      )}
      {!detail.restricted && (
        <>
          <OriginalPanel detail={detail} />
          <Panel title="Statusgeschiedenis" sub="Melding en ticket">
            <AlertTimeline history={detail.history} />
          </Panel>
        </>
      )}
    </div>
  );
}
