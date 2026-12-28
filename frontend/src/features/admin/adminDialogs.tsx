import { Field } from '../../components/Ui';
import { roles } from '../../types/domain';
import { text } from '../shared/dialogFields';
import type { DialogDefinition, DialogProps } from '../shared/dialogTypes';
import {
  organizationFormDefaults,
  organizationFormPayload,
  userFormDefaults,
  userFormPayload,
} from './adminDialogModel';

export function getAdminDialog({ state: currentState, run }: DialogProps): DialogDefinition | null {
  const account = currentState.users.find((item) => item.id === currentState.selected);
  let title: string;
  let fields: DialogDefinition['fields'];
  let submit: DialogDefinition['submit'];

  switch (currentState.modal) {
    case 'customer':
    case 'customerEdit': {
      const editing = currentState.modal === 'customerEdit';
      const org = currentState.orgs.find(
        (organization) => organization.id === currentState.selected,
      );
      if (editing && !org) {
        return null;
      }
      const defaults = organizationFormDefaults(editing ? org : undefined);
      title = editing ? 'Klant bewerken' : 'Klant toevoegen';
      fields = (
        <div className="fragment">{text('name', 'Organisatienaam', true, defaults.name, 120)}</div>
      );
      submit = (values) =>
        run(
          editing ? `organizations/${org.id}` : 'organizations',
          organizationFormPayload(values),
          editing ? 'Klantinstellingen gewijzigd.' : 'Klant aangemaakt.',
        );
      break;
    }
    case 'user':
    case 'userAccess': {
      const editing = currentState.modal === 'userAccess';
      if (editing && !account) {
        return null;
      }
      const defaults = userFormDefaults(editing ? account : undefined);
      title = editing ? 'Gebruiker bewerken' : 'Gebruiker toevoegen';
      fields = (
        <div className="fragment">
          {text('name', 'Volledige naam', true, defaults.name, 120)}
          <Field label="E-mailadres">
            <input
              name="email"
              type="email"
              required
              maxLength={120}
              defaultValue={defaults.email}
            />
          </Field>
          <Field
            label={editing ? 'Nieuw wachtwoord (optioneel)' : 'Wachtwoord (minimaal 8 tekens)'}
          >
            <input
              name="password"
              type="password"
              minLength={8}
              required={!editing}
              autoComplete="new-password"
            />
          </Field>
          {editing && (
            <small>
              Laat leeg om het bestaande wachtwoord te behouden. Een nieuw wachtwoord vereist
              hoofdletter, kleine letter, cijfer en speciaal teken.
            </small>
          )}
          <Field label="Rol">
            <select name="role" defaultValue={defaults.role}>
              {roles.map((role) => (
                <option key={role}>{role}</option>
              ))}
            </select>
          </Field>
          {editing && (
            <Field label="Accountstatus">
              <select name="isActive" defaultValue={defaults.isActive ? 'true' : 'false'}>
                <option value="true">Actief</option>
                <option value="false">Inactief</option>
              </select>
            </Field>
          )}
          <fieldset>
            <legend>Klanttoegang</legend>
            {currentState.orgs.map((organization) => (
              <label className="check" key={organization.id}>
                <input
                  type="checkbox"
                  name={'org_' + organization.id}
                  defaultChecked={defaults.organizationIds.includes(organization.id)}
                />
                {organization.name}
              </label>
            ))}
          </fieldset>
          {editing && (
            <small>
              Een inactief account kan niet inloggen. Historische gegevens blijven behouden.
            </small>
          )}
        </div>
      );
      submit = (values) =>
        run(
          editing ? `users/${account.id}` : 'users',
          userFormPayload(values, editing),
          'Gebruikersgegevens opgeslagen.',
        );
      break;
    }
    default:
      return null;
  }

  return { title, fields, submit };
}
