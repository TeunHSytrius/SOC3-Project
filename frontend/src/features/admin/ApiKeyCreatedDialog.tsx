import { useEffect, useRef, useState } from 'react';
import { Button, Field } from '../../components/Ui';
import type { CreateApiKeyResponse } from '../../types/apiKey';

interface ApiKeyCreatedDialogProps {
  createdKey: CreateApiKeyResponse;
  scopeName: string;
  onClose: () => void;
}

export default function ApiKeyCreatedDialog({
  createdKey,
  scopeName,
  onClose,
}: ApiKeyCreatedDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const [copied, setCopied] = useState(false);
  const [copyError, setCopyError] = useState('');

  useEffect(() => {
    const dialog = dialogRef.current;

    if (!dialog) return;

    dialog.showModal();

    return () => {
      dialog.close();
    };
  }, []);

  async function copyApiKey() {
    setCopyError('');
    setCopied(false);

    try {
      await navigator.clipboard.writeText(createdKey.apiKey);
      setCopied(true);
    } catch {
      setCopyError('Kopiëren is mislukt. Selecteer de sleutel en kopieer deze handmatig.');
    }
  }

  return (
    <dialog
      ref={dialogRef}
      className="dialog"
      style={{ margin: 'auto' }}
      aria-labelledby="api-key-created-title"
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
    >
      <div className="dialoghead">
        <h2 id="api-key-created-title">API-sleutel aangemaakt</h2>

        <button type="button" aria-label="Sluiten" onClick={onClose}>
          ×
        </button>
      </div>

      <div className="fragment">
        <p>
          De API-sleutel voor <strong>{createdKey.name}</strong> is succesvol aangemaakt.
        </p>

        <div>
          <strong>Klant:</strong> {createdKey.tenantName}
        </div>

        <div>
          <strong>Scope:</strong> {scopeName}
        </div>

        <div className="notice" role="status">
          Bewaar deze sleutel veilig. Na het sluiten van dit venster kan de volledige sleutel niet
          opnieuw worden bekeken.
        </div>

        <Field label="API-sleutel">
          <input
            type="text"
            value={createdKey.apiKey}
            readOnly
            autoComplete="off"
            spellCheck={false}
            onFocus={(event) => event.currentTarget.select()}
          />
        </Field>

        <Button onClick={() => void copyApiKey()}>
          {copied ? 'Gekopieerd' : 'Sleutel kopiëren'}
        </Button>

        {copied && <small role="status">De API-sleutel is gekopieerd naar het klembord.</small>}

        {copyError && (
          <div className="error" role="alert">
            {copyError}
          </div>
        )}
      </div>

      <div className="actions">
        <Button primary onClick={onClose}>
          Sluiten
        </Button>
      </div>
    </dialog>
  );
}
