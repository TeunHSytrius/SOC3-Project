import { Badge, Button, PageHeader, Panel } from '../../components/Ui';
import { fmt } from '../../types/domain';
import DemoAlertTimeline from './DemoAlertTimeline';
import { priorityKind, statusKind } from './demoAlertPresentation';
import type { DemoAlert } from './demoAlerts';

interface DemoAlertDetailsProps {
  alert: DemoAlert;
  onBack: () => void;
}

function OptionalValue({ value }: { value?: string }) {
  return value ? <>{value}</> : <span className="demo-detail-missing">Nog niet beschikbaar</span>;
}

export default function DemoAlertDetails({ alert, onBack }: DemoAlertDetailsProps) {
  return (
    <div className="fragment">
      <PageHeader
        title={alert.title}
        sub={`${alert.number} · Voorbeeldmelding`}
        action={<Button onClick={onBack}>Terug naar alerts</Button>}
      />
      <Panel title="Melding" sub={alert.organizationName}>
        <div className="demo-detail">
          <div className="demo-detail-status">
            <Badge value={alert.priority} kind={priorityKind(alert.priority)} />
            <Badge value={alert.status} kind={statusKind(alert.status)} />
          </div>
          <p>{alert.description}</p>
          <dl>
            <dt>Bron</dt>
            <dd>{alert.source}</dd>
            <dt>Ontvangen</dt>
            <dd>{fmt(alert.receivedAt)}</dd>
            <dt>Voorbeeld-IP</dt>
            <dd>
              <code>{alert.sourceIp}</code>
            </dd>
            <dt>Organisatie</dt>
            <dd>{alert.organizationName}</dd>
            <dt>Classificatie</dt>
            <dd>
              <OptionalValue value={alert.classification} />
            </dd>
            <dt>Eigenaar</dt>
            <dd>
              <OptionalValue value={alert.owner} />
            </dd>
            <dt>Deadline</dt>
            <dd>
              <OptionalValue value={alert.deadline && fmt(alert.deadline)} />
            </dd>
          </dl>
        </div>
      </Panel>
      <Panel title="Statusgeschiedenis" sub="Voorbeeldgegevens">
        <DemoAlertTimeline history={alert.history} />
      </Panel>
    </div>
  );
}
