import { useEffect, useState, type FormEvent } from 'react';
import { Button, Panel } from '../../components/Ui';
import { api } from '../../services/api';
import { fmt } from '../../types/domain';

interface AssignmentOptions {
  deadline: string;
  rowVersion: string;
  owners: { id: string; name: string }[];
}

export default function TicketAssignmentForm({
  route,
  onAssigned,
}: {
  route: string;
  onAssigned: () => void;
}) {
  const [options, setOptions] = useState<AssignmentOptions>();
  const [error, setError] = useState('');
  const [pending, setPending] = useState(false);
  const [override, setOverride] = useState(false);

  useEffect(() => {
    let active = true;
    api<AssignmentOptions | undefined>(route)
      .then((result) => {
        if (active) setOptions(result);
      })
      .catch((failure: unknown) => {
        if (active)
          setError(failure instanceof Error ? failure.message : 'Toewijzing niet geladen.');
      });
    return () => {
      active = false;
    };
  }, [route]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!options || pending) return;

    const fields = new FormData(event.currentTarget);
    const date = fields.get('deadline');
    setError('');
    setPending(true);
    try {
      await api(route, {
        ownerId: fields.get('owner'),
        priority: fields.get('priority'),
        rowVersion: options.rowVersion,
        overrideDeadline: typeof date === 'string' && date ? new Date(date).toISOString() : null,
        overrideReason: fields.get('reason'),
      });
      setOptions(undefined);
      onAssigned();
    } catch (failure) {
      setError(
        failure instanceof Error ? failure.message : 'Het ticket kon niet worden toegewezen.',
      );
    } finally {
      setPending(false);
    }
  }

  if (!options && !error) return null;

  return (
    <Panel title="Ticket toewijzen">
      {error && <p role="alert">{error}</p>}
      {options &&
        (options.owners.length === 0 ? (
          <p>Er is geen beschikbare System Owner in deze werkruimte.</p>
        ) : (
          <form onSubmit={submit}>
            <p>SLA-deadline {fmt(options.deadline)}</p>
            <label>
              System Owner
              <select name="owner" defaultValue="" required>
                <option value="" disabled>
                  Kies een eigenaar
                </option>
                {options.owners.map((owner) => (
                  <option key={owner.id} value={owner.id}>
                    {owner.name}
                  </option>
                ))}
              </select>
            </label>
            <label>
              Prioriteit
              <select name="priority" defaultValue="" required>
                <option value="" disabled>
                  Kies een prioriteit
                </option>
                <option value="Low">Laag</option>
                <option value="Moderate">Normaal</option>
                <option value="High">Hoog</option>
                <option value="Urgent">Urgent</option>
                <option value="Immediate">Onmiddellijk</option>
              </select>
            </label>
            <label>
              <input
                type="checkbox"
                checked={override}
                onChange={(event) => setOverride(event.target.checked)}
              />
              Afwijkende deadline
            </label>
            {override && (
              <>
                <label>
                  Deadline
                  <input name="deadline" type="datetime-local" required />
                </label>
                <label>
                  Motivatie
                  <textarea name="reason" maxLength={500} required />
                </label>
              </>
            )}
            <Button type="submit" disabled={pending}>
              {pending ? 'Opslaan' : 'Toewijzen'}
            </Button>
          </form>
        ))}
    </Panel>
  );
}
