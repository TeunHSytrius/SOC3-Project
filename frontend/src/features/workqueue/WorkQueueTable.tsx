import { Badge, Table } from '../../components/Ui';
import { fmt } from '../../types/domain';
import { slaStatusLabel } from '../shared/slaIndicatorData';
import {
  priorityKind,
  priorityLabel,
  responsibleLabel,
  statusKind,
  statusLabel,
  ticketStatusLabel,
  type WorkQueueItem,
} from './workQueue';

interface WorkQueueTableProps {
  items: WorkQueueItem[];
  onOpen: (item: WorkQueueItem) => void;
}

function Missing({ children = 'Niet beschikbaar' }: { children?: string }) {
  return <span className="workqueue-missing">{children}</span>;
}

export default function WorkQueueTable({ items, onOpen }: WorkQueueTableProps) {
  return (
    <Table
      head={[
        'Melding',
        'Klant',
        'Bron',
        'Prioriteit',
        'Status',
        'Verantwoordelijke',
        'SLA',
        'Ontvangen',
      ]}
      empty={!items.length}
    >
      {items.map((item) => (
        <tr key={item.id}>
          <td>
            <button type="button" className="rowlink" onClick={() => onOpen(item)}>
              {item.title ?? item.ticketNumber ?? item.number}
            </button>
            <small>{item.number}</small>
          </td>
          <td>{item.organizationName}</td>
          <td>{item.source ?? <Missing />}</td>
          <td>
            <Badge value={priorityLabel(item.priority)} kind={priorityKind(item.priority)} />
          </td>
          <td>
            <Badge value={statusLabel(item.status)} kind={statusKind(item.status)} />
            {item.ticketNumber && (
              <small>
                {item.ticketNumber} · {ticketStatusLabel(item.ticketStatus)}
              </small>
            )}
          </td>
          <td>
            {item.ownerName ?? <Missing>Niet toegewezen</Missing>}
            {item.responsibleFor !== 'Alert' && (
              <small>via {responsibleLabel(item.responsibleFor)}</small>
            )}
          </td>
          <td>
            {item.slaStatus ? slaStatusLabel(item.slaStatus) : <Missing />}
            {item.deadline && <small>{fmt(item.deadline)}</small>}
          </td>
          <td>{fmt(item.receivedAt)}</td>
        </tr>
      ))}
    </Table>
  );
}
