import { useEffect, useState } from 'react';
import { Button, PageHeader, Panel } from '../../components/Ui';
import { api } from '../../services/api';

interface Totals {
  started: number;
  completedOnTime: number;
  completedLate: number;
  overdue: number;
  inWarning: number;
  onTimePercentage: number | null;
  averageCompletedSeconds: number | null;
}

interface ReportCustomer {
  name: string;
  currentPolicy: { version: string; responseMinutes: number; resolutionMinutes: number } | null;
  missingPolicy: number;
  totals: {
    organizationId: string;
    response: Totals;
    resolution: Totals;
    versions: { version: string; response: Totals; resolution: Totals }[];
  };
}

const day = 86_400_000;
const dateOnly = (time: number) => new Date(time).toISOString().slice(0, 10);
const number = new Intl.NumberFormat('nl-NL', { maximumFractionDigits: 1 });

function Measurement({ title, totals }: { title: string; totals: Totals }) {
  return (
    <tr>
      <th scope="row">{title}</th>
      <td>{totals.started}</td>
      <td>
        {totals.onTimePercentage === null ? '—' : `${number.format(totals.onTimePercentage)}%`}
      </td>
      <td>
        {totals.averageCompletedSeconds === null
          ? '—'
          : number.format(totals.averageCompletedSeconds / 60)}
      </td>
      <td>{totals.overdue + totals.completedLate}</td>
      <td>{totals.inWarning}</td>
    </tr>
  );
}

function Metrics({ response, resolution }: { response: Totals; resolution: Totals }) {
  return (
    <table>
      <thead>
        <tr>
          <th>Meting</th>
          <th>Aantal</th>
          <th>Op tijd</th>
          <th>Gemiddeld in minuten</th>
          <th>Overschreden</th>
          <th>Waarschuwing</th>
        </tr>
      </thead>
      <tbody>
        <Measurement title="Reactie" totals={response} />
        <Measurement title="Afhandeling" totals={resolution} />
      </tbody>
    </table>
  );
}

export default function SlaReportPage({ organizationId }: { organizationId: string }) {
  const [from, setFrom] = useState(() => dateOnly(Date.now() - 29 * day));
  const [through, setThrough] = useState(() => dateOnly(Date.now()));
  const [result, setResult] = useState<{
    route: string;
    data?: ReportCustomer[];
    error?: string;
  }>();
  const [reload, setReload] = useState(0);
  const valid = from !== '' && through !== '' && from <= through;
  const route = valid
    ? 'sla-report?' +
      new URLSearchParams({
        from: new Date(from).toISOString(),
        to: new Date(new Date(through).getTime() + day).toISOString(),
        ...(organizationId ? { organizationId } : {}),
      })
    : '';

  useEffect(() => {
    if (!route) return;
    let active = true;
    api<ReportCustomer[]>(route)
      .then((data) => {
        if (active) setResult({ route, data });
      })
      .catch((failure: unknown) => {
        if (active)
          setResult({
            route,
            error: failure instanceof Error ? failure.message : 'Rapportage niet geladen.',
          });
      });
    return () => {
      active = false;
    };
  }, [route, reload]);

  const current = result?.route === route ? result : undefined;
  return (
    <div className="fragment">
      <PageHeader title="SLA-rapportage" sub="Reactie en afhandeling per klant" />
      <Panel title="Periode">
        <label>
          Vanaf UTC
          <input type="date" value={from} onChange={(event) => setFrom(event.target.value)} />
        </label>
        <label>
          Tot en met UTC
          <input type="date" value={through} onChange={(event) => setThrough(event.target.value)} />
        </label>
        <Button onClick={() => setReload((count) => count + 1)} disabled={!valid}>
          Vernieuwen
        </Button>
      </Panel>
      {!valid ? (
        <p role="alert">Kies een geldige periode.</p>
      ) : current?.error ? (
        <p role="alert">{current.error}</p>
      ) : !current?.data ? (
        <p role="status">Rapportage laden…</p>
      ) : current.data.length === 0 ? (
        <p>Er zijn geen toegankelijke klanten.</p>
      ) : (
        current.data.map((customer) => (
          <Panel key={customer.totals.organizationId} title={customer.name}>
            {customer.currentPolicy ? (
              <p>
                Beleid {customer.currentPolicy.version} · reactie{' '}
                {customer.currentPolicy.responseMinutes} min · afhandeling{' '}
                {customer.currentPolicy.resolutionMinutes} min
              </p>
            ) : (
              <p>Er is geen actief SLA-beleid.</p>
            )}
            {customer.missingPolicy > 0 && (
              <p>{customer.missingPolicy} metingen zonder beleidsversie.</p>
            )}
            <Metrics response={customer.totals.response} resolution={customer.totals.resolution} />
            {customer.totals.versions.map((version) => (
              <details key={version.version}>
                <summary>Versie {version.version}</summary>
                <Metrics response={version.response} resolution={version.resolution} />
              </details>
            ))}
          </Panel>
        ))
      )}
    </div>
  );
}
