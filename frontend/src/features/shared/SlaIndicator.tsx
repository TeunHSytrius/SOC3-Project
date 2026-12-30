import { fmt } from '../../types/domain';
import { slaIndicatorSections, type SlaIndicatorData } from './slaIndicatorData';

export function SlaIndicator({ data }: { data: SlaIndicatorData }) {
  return (
    <section aria-label="SLA">
      {slaIndicatorSections(data).map((section) => (
        <div key={section.title}>
          <h3>{section.title}</h3>
          <dl>
            <dt>Status</dt>
            <dd>{section.statusLabel}</dd>
            <dt>Startmoment</dt>
            <dd>{section.startedAt ? fmt(section.startedAt) : '—'}</dd>
            <dt>{section.completionLabel}</dt>
            <dd>{section.completedAt ? fmt(section.completedAt) : '—'}</dd>
            <dt>Deadline</dt>
            <dd>{section.deadline ? fmt(section.deadline) : '—'}</dd>
            {section.policyDeadline && (
              <>
                <dt>Oorspronkelijke SLA-deadline</dt>
                <dd>{fmt(section.policyDeadline)}</dd>
              </>
            )}
            <dt>Resterende tijd</dt>
            <dd>{section.remainingLabel}</dd>
          </dl>
        </div>
      ))}
    </section>
  );
}
