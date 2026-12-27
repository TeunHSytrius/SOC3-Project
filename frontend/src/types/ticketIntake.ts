export interface RegisterTicketRequest {
  title: string;
  description: string;
  alertRowVersion: string;
}

export interface HandoverTicketRequest {
  analystId: string;
  explanation: string;
  alertRowVersion: string;
  ticketRowVersion: string;
}

export interface TicketIntakeResponse {
  organizationId: string;
  scopeId: string;
  alertId: string;
  ticketId: string;
  ticketNumber: string;
  source: string;
  title: string;
  description: string;
  alertStatus: string;
  ticketStatus: string;
  ownerId: string | null;
  receivedAt: string;
  registeredAt: string;
  alertRowVersion: string;
  ticketRowVersion: string;
}

export interface TicketIntakeItem {
  alertId: string;
  scopeId: string;
  alertNumber: string;
  title: string;
  description: string;
  source: string;
  alertStatus: string;
  receivedAt: string;
  ticketId: string | null;
  ticketNumber: string | null;
  registeredAt: string | null;
  alertRowVersion: string;
  ticketRowVersion: string | null;
}

export interface TicketIntakePage {
  items: TicketIntakeItem[];
  page: number;
  hasMore: boolean;
}

export interface IntakeAnalyst {
  id: string;
  name: string;
}
