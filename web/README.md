# InovaBank PJ — Frontend Web

Interface web empresarial construída com **Svelte 5 (runes)**, **SvelteKit**, **TypeScript**, **Tailwind CSS v4** e **Lucide Svelte**.

## Pré-requisitos

- Node.js 20+
- Backend `InovaBank.Api` em execução (padrão: `http://localhost:8080/api/v1`)

## Configuração

Opcionalmente, defina a URL base da API em `web/.env`:

```env
PUBLIC_API_BASE_URL=http://localhost:8080/api/v1
```

Quando omitida, o cliente utiliza `http://localhost:8080/api/v1` por padrão.

## Executar localmente

```bash
cd web
pnpm install
pnpm run dev
```

A aplicação ficará disponível em `http://localhost:5173`.

## Verificação e build

```bash
npm run check
npm run build
```

## Estrutura principal

- `src/app.css` — Tokens de design (claro padrão + suporte `.dark` / `[data-theme="dark"]`)
- `src/lib/types/api.ts` — Contratos TypeScript alinhados à API InovaBank
- `src/lib/api/client.ts` — Cliente HTTP tipado com suporte a idempotência (`crypto.randomUUID()`)
- `src/lib/state/account.svelte.ts` — Store reativo em runes (`$state`) persistido em `localStorage`
- `src/lib/components/ui/` — Primitivos de UI (`Button`, `Card`, `Badge`, `Input`, `ProgressSteps`)
- `src/routes/+layout.svelte` — Shell bancário PJ responsivo (sidebar fixa + topbar minimalista)
