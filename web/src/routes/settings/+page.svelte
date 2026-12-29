<script lang="ts">
	import {
		AlertTriangle,
		Building2,
		Check,
		CheckCircle2,
		Copy,
		LogOut,
		PlusCircle,
		RefreshCw,
		ShieldAlert
	} from 'lucide-svelte';
	import { apiClient, ApiError } from '$lib/api/client';
	import { Badge, Button, Card } from '$lib/components/ui';
	import { accountStore } from '$lib/state/account.svelte';
	import { normalizeAccountStatus, type AccountStatus } from '$lib/types/api';

	let loading = $state(false);
	let loadError = $state<string | null>(null);
	let lastLoadedId = $state<string | null>(null);

	let copiedId = $state(false);
	let copyTimeout: ReturnType<typeof setTimeout> | null = null;

	// Status change state
	let pendingStatus = $state<Exclude<AccountStatus, 'Encerrada'> | null>(null);
	let changingStatus = $state(false);
	let statusFeedback = $state<{ type: 'success' | 'error'; message: string } | null>(null);

	// Close account state
	let confirmingClose = $state(false);
	let closingAccount = $state(false);
	let closeFeedback = $state<{ type: 'success' | 'error'; message: string } | null>(null);

	$effect(() => {
		const id = accountStore.accountId;
		if (!id) {
			lastLoadedId = null;
			return;
		}
		if (id === lastLoadedId) return;
		lastLoadedId = id;
		void refreshAccount(id);
	});

	async function refreshAccount(id: string): Promise<void> {
		loading = true;
		loadError = null;
		try {
			const [acct, bal] = await Promise.all([
				apiClient.getAccountById(id),
				apiClient.getBalance(id).catch(() => null)
			]);
			accountStore.setAccount(acct);
			if (bal) {
				accountStore.setBalance(bal);
			}
		} catch (err) {
			loadError =
				err instanceof ApiError || err instanceof Error
					? err.message
					: 'Não foi possível carregar os dados da conta.';
		} finally {
			loading = false;
		}
	}

	const account = $derived(accountStore.account);
	const accountStatus = $derived(account ? normalizeAccountStatus(account.status) : null);
	const statusVariant = $derived(
		accountStatus === 'Ativa'
			? 'success'
			: accountStatus === 'Bloqueada'
				? 'warning'
				: 'danger'
	);

	const currentBalance = $derived(
		accountStore.balance?.saldo ?? account?.balance ?? null
	);
	const hasPositiveBalance = $derived(currentBalance !== null && currentBalance > 0);
	const isClosed = $derived(accountStatus === 'Encerrada');

	function formatBRL(value: number): string {
		return new Intl.NumberFormat('pt-BR', {
			style: 'currency',
			currency: 'BRL'
		}).format(value);
	}

	function formatCnpj(raw: string): string {
		const digits = raw.replace(/\D/g, '');
		if (digits.length !== 14) return raw;
		return `${digits.slice(0, 2)}.${digits.slice(2, 5)}.${digits.slice(5, 8)}/${digits.slice(8, 12)}-${digits.slice(12)}`;
	}

	async function handleCopyAccountId(): Promise<void> {
		const id = account?.id ?? accountStore.accountId;
		if (!id) return;
		try {
			await navigator.clipboard.writeText(id);
			copiedId = true;
			if (copyTimeout) clearTimeout(copyTimeout);
			copyTimeout = setTimeout(() => {
				copiedId = false;
			}, 2000);
		} catch {
			copiedId = false;
		}
	}

	function requestStatusChange(target: Exclude<AccountStatus, 'Encerrada'>): void {
		statusFeedback = null;
		if (accountStatus === target || isClosed) return;
		pendingStatus = target;
	}

	async function confirmStatusChange(): Promise<void> {
		const id = accountStore.accountId;
		const target = pendingStatus;
		if (!id || !target) return;

		changingStatus = true;
		statusFeedback = null;
		try {
			await apiClient.changeStatus(id, { status: target });
			const updated = await apiClient.getAccountById(id);
			accountStore.setAccount(updated);
			pendingStatus = null;
			statusFeedback = {
				type: 'success',
				message: `Status da conta atualizado para ${target}.`
			};
		} catch (err) {
			statusFeedback = {
				type: 'error',
				message:
					err instanceof ApiError || err instanceof Error
						? err.message
						: 'Não foi possível alterar o status da conta.'
			};
		} finally {
			changingStatus = false;
		}
	}

	async function handleCloseAccount(): Promise<void> {
		const id = accountStore.accountId;
		if (!id || hasPositiveBalance || isClosed) return;

		closingAccount = true;
		closeFeedback = null;
		try {
			await apiClient.closeAccount(id);
			confirmingClose = false;
			try {
				const updated = await apiClient.getAccountById(id);
				accountStore.setAccount(updated);
			} catch {
				if (account) {
					accountStore.setAccount({ ...account, status: 'Encerrada' });
				}
			}
			closeFeedback = {
				type: 'success',
				message: 'Conta encerrada com sucesso.'
			};
		} catch (err) {
			closeFeedback = {
				type: 'error',
				message:
					err instanceof ApiError || err instanceof Error
						? err.message
						: 'Não foi possível encerrar a conta.'
			};
		} finally {
			closingAccount = false;
		}
	}

	function handleDisconnect(): void {
		pendingStatus = null;
		confirmingClose = false;
		statusFeedback = null;
		closeFeedback = null;
		accountStore.clearAccount();
	}
</script>

<svelte:head>
	<title>Configurações da Conta · InovaBank PJ</title>
</svelte:head>

<div class="mx-auto flex w-full max-w-3xl flex-col gap-6">
	<header class="flex flex-wrap items-start justify-between gap-3">
		<div class="flex flex-col gap-1">
			<h1 class="text-2xl font-semibold tracking-tight text-[var(--text)]">
				Configurações da Conta
			</h1>
			<p class="text-sm text-[var(--text-muted)]">
				Consulte os dados cadastrais da empresa, altere o status operacional ou encerre a conta.
			</p>
		</div>

		{#if accountStore.accountId}
			<Button
				variant="secondary"
				size="sm"
				loading={loading}
				onclick={() => accountStore.accountId && refreshAccount(accountStore.accountId)}
			>
				{#if !loading}
					<RefreshCw class="h-3.5 w-3.5" />
				{/if}
				Atualizar dados
			</Button>
		{/if}
	</header>

	{#if !accountStore.accountId}
		<Card class="flex flex-col items-center gap-4 py-10 text-center">
			<span
				class="flex h-12 w-12 items-center justify-center rounded-full bg-[var(--brand-soft)] text-[var(--brand-text)]"
			>
				<Building2 class="h-6 w-6" />
			</span>
			<div class="flex max-w-md flex-col gap-1">
				<h2 class="text-base font-semibold text-[var(--text)]">Nenhuma conta conectada</h2>
				<p class="text-sm text-[var(--text-muted)]">
					Conecte uma conta existente ou abra uma nova conta PJ para visualizar e gerenciar as configurações.
				</p>
			</div>
			<div class="flex flex-wrap items-center justify-center gap-3 pt-1">
				<a
					href="/onboarding"
					class="inline-flex h-10 items-center justify-center gap-2 rounded-[var(--radius-sm)] bg-[var(--brand)] px-4 text-sm font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
				>
					<PlusCircle class="h-4 w-4" />
					Abrir conta PJ
				</a>
				<a
					href="/"
					class="inline-flex h-10 items-center justify-center gap-2 rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface)] px-4 text-sm font-medium text-[var(--text)] transition-colors hover:bg-[var(--surface-muted)]"
				>
					Conectar conta
				</a>
			</div>
		</Card>
	{:else}
		{#if loadError}
			<div
				role="alert"
				class="flex items-start justify-between gap-3 rounded-[var(--radius-md)] border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]"
			>
				<div class="flex items-start gap-2.5">
					<AlertTriangle class="mt-0.5 h-4 w-4 shrink-0" />
					<p>{loadError}</p>
				</div>
				<Button
					variant="ghost"
					size="sm"
					onclick={() => accountStore.accountId && refreshAccount(accountStore.accountId)}
				>
					Tentar novamente
				</Button>
			</div>
		{/if}

		<!-- Dados da empresa -->
		<Card class="flex flex-col gap-5">
			<div class="flex flex-wrap items-center justify-between gap-3">
				<div class="flex items-center gap-2.5">
					<Building2 class="h-5 w-5 text-[var(--brand-text)]" />
					<h2 class="text-base font-semibold text-[var(--text)]">Dados da empresa</h2>
				</div>
				{#if accountStatus}
					<Badge variant={statusVariant}>{accountStatus}</Badge>
				{/if}
			</div>

			{#if loading && !account}
				<p class="py-4 text-sm text-[var(--text-muted)]">Carregando dados da conta...</p>
			{:else if account}
				<dl class="grid grid-cols-1 gap-4 sm:grid-cols-2">
					<div class="flex flex-col gap-0.5">
						<dt class="text-xs font-medium text-[var(--text-muted)]">Razão Social</dt>
						<dd class="text-sm font-medium text-[var(--text)]">{account.razaoSocial}</dd>
					</div>

					<div class="flex flex-col gap-0.5">
						<dt class="text-xs font-medium text-[var(--text-muted)]">CNPJ</dt>
						<dd class="text-sm font-medium tabular-nums text-[var(--text)]">
							{formatCnpj(account.cnpj)}
						</dd>
					</div>

					<div class="flex flex-col gap-0.5">
						<dt class="text-xs font-medium text-[var(--text-muted)]">Agência</dt>
						<dd class="text-sm font-medium tabular-nums text-[var(--text)]">{account.agencia}</dd>
					</div>

					<div class="flex flex-col gap-0.5">
						<dt class="text-xs font-medium text-[var(--text-muted)]">Saldo atual</dt>
						<dd class="text-sm font-semibold tabular-nums text-[var(--text)]">
							{#if accountStore.hideBalance}
								R$ ••••••
							{:else if currentBalance !== null}
								{formatBRL(currentBalance)}
							{:else}
								—
							{/if}
						</dd>
					</div>

					<div class="flex flex-col gap-1 sm:col-span-2">
						<dt class="text-xs font-medium text-[var(--text-muted)]">Account ID</dt>
						<dd
							class="flex items-center justify-between gap-2 rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface-muted)] px-3 py-2"
						>
							<span class="min-w-0 break-all font-mono text-xs text-[var(--text)]">
								{account.id}
							</span>
							<Button
								variant="secondary"
								size="sm"
								onclick={handleCopyAccountId}
								aria-label="Copiar ID da conta"
							>
								{#if copiedId}
									<Check class="h-3.5 w-3.5 text-[var(--success)]" />
									Copiado
								{:else}
									<Copy class="h-3.5 w-3.5" />
									Copiar
								{/if}
							</Button>
						</dd>
					</div>

					<div class="flex flex-col gap-1 sm:col-span-2">
						<dt class="text-xs font-medium text-[var(--text-muted)]">Documento (S3 Key)</dt>
						<dd
							class="break-all rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface-muted)] px-3 py-2 font-mono text-xs text-[var(--text-muted)]"
						>
							{account.imagemDocumentoPath || '—'}
						</dd>
					</div>
				</dl>
			{:else}
				<p class="text-sm text-[var(--text-muted)]">
					Não foi possível exibir os detalhes completos da conta ID
					<span class="font-mono text-xs">{accountStore.accountId}</span>.
				</p>
			{/if}

			<div
				class="flex flex-wrap items-center justify-between gap-3 border-t border-[var(--border)] pt-4"
			>
				<p class="text-xs text-[var(--text-muted)]">
					Trocar ou desconectar remove apenas a sessão local neste navegador.
				</p>
				<Button variant="secondary" size="sm" onclick={handleDisconnect}>
					<LogOut class="h-3.5 w-3.5" />
					Trocar / desconectar conta
				</Button>
			</div>
		</Card>

		<!-- Alterar status da conta -->
		<Card class="flex flex-col gap-4">
			<div class="flex flex-col gap-1">
				<h2 class="text-base font-semibold text-[var(--text)]">Alterar status da conta</h2>
				<p class="text-sm text-[var(--text-muted)]">
					Bloqueie temporariamente a conta para impedir novas movimentações ou reative-a quando desejar.
				</p>
			</div>

			{#if isClosed}
				<div
					class="rounded-[var(--radius-md)] border border-[var(--border)] bg-[var(--surface-muted)] px-4 py-3 text-sm text-[var(--text-muted)]"
				>
					Esta conta está <strong>Encerrada</strong> e não permite alteração de status.
				</div>
			{:else}
				<div class="flex flex-wrap items-center gap-3">
					<Button
						variant={accountStatus === 'Ativa' ? 'primary' : 'secondary'}
						disabled={accountStatus === 'Ativa' || changingStatus}
						onclick={() => requestStatusChange('Ativa')}
					>
						Ativa
					</Button>
					<Button
						variant={accountStatus === 'Bloqueada' ? 'primary' : 'secondary'}
						disabled={accountStatus === 'Bloqueada' || changingStatus}
						onclick={() => requestStatusChange('Bloqueada')}
					>
						Bloqueada
					</Button>
				</div>

				{#if pendingStatus}
					<div
						class="flex flex-col gap-3 rounded-[var(--radius-md)] border border-[var(--warning)]/30 bg-[var(--warning-soft)] p-4 text-sm"
					>
						<div class="flex items-start gap-2.5 text-[var(--warning)]">
							<AlertTriangle class="mt-0.5 h-4 w-4 shrink-0" />
							<p>
								Confirma a alteração do status desta conta de
								<strong>{accountStatus ?? 'atual'}</strong> para
								<strong>{pendingStatus}</strong>?
							</p>
						</div>
						<div class="flex flex-wrap items-center gap-2">
							<Button
								variant="primary"
								size="sm"
								loading={changingStatus}
								onclick={confirmStatusChange}
							>
								Confirmar alteração
							</Button>
							<Button
								variant="secondary"
								size="sm"
								disabled={changingStatus}
								onclick={() => (pendingStatus = null)}
							>
								Cancelar
							</Button>
						</div>
					</div>
				{/if}
			{/if}

			{#if statusFeedback}
				<div
					role={statusFeedback.type === 'error' ? 'alert' : 'status'}
					class="flex items-start gap-2.5 rounded-[var(--radius-md)] px-4 py-3 text-sm {statusFeedback.type === 'success'
						? 'border border-[var(--success)]/30 bg-[var(--success-soft)] text-[var(--success)]'
						: 'border border-[var(--danger)]/30 bg-[var(--danger-soft)] text-[var(--danger)]'}"
				>
					{#if statusFeedback.type === 'success'}
						<CheckCircle2 class="mt-0.5 h-4 w-4 shrink-0" />
					{:else}
						<AlertTriangle class="mt-0.5 h-4 w-4 shrink-0" />
					{/if}
					<p>{statusFeedback.message}</p>
				</div>
			{/if}
		</Card>

		<!-- Zona de perigo — Encerrar conta -->
		<Card class="flex flex-col gap-4 border-[var(--danger)]/40">
			<div class="flex items-start gap-3">
				<span
					class="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[var(--danger-soft)] text-[var(--danger)]"
				>
					<ShieldAlert class="h-5 w-5" />
				</span>
				<div class="flex flex-col gap-1">
					<h2 class="text-base font-semibold text-[var(--danger)]">
						Zona de perigo — Encerrar conta
					</h2>
					<p class="text-sm text-[var(--text-muted)]">
						O encerramento é permanente. Para encerrar a conta, o saldo disponível precisa estar exatamente em
						<strong class="text-[var(--text)]">R$ 0,00</strong>.
					</p>
				</div>
			</div>

			{#if isClosed}
				<div
					class="rounded-[var(--radius-md)] border border-[var(--border)] bg-[var(--surface-muted)] px-4 py-3 text-sm text-[var(--text-muted)]"
				>
					Esta conta já foi encerrada. Você pode desconectar a sessão local para acessar outra conta.
				</div>
			{:else if hasPositiveBalance && currentBalance !== null}
				<div
					class="flex flex-col gap-2 rounded-[var(--radius-md)] border border-[var(--warning)]/30 bg-[var(--warning-soft)] px-4 py-3 text-sm text-[var(--warning)] sm:flex-row sm:items-center sm:justify-between"
				>
					<p>
						Saldo atual:
						<strong>{accountStore.hideBalance ? 'R$ ••••••' : formatBRL(currentBalance)}</strong>.
						Transfira ou saque o saldo antes de encerrar.
					</p>
					<a
						href="/transactions?type=withdraw"
						class="shrink-0 font-medium underline hover:opacity-80"
					>
						Zerar saldo
					</a>
				</div>
			{/if}

			{#if !isClosed}
				{#if confirmingClose}
					<div
						class="flex flex-col gap-3 rounded-[var(--radius-md)] border border-[var(--danger)]/40 bg-[var(--danger-soft)] p-4 text-sm"
					>
						<p class="font-medium text-[var(--danger)]">
							Tem certeza de que deseja encerrar permanentemente esta conta PJ? Esta ação não pode ser desfeita.
						</p>
						<div class="flex flex-wrap items-center gap-2">
							<Button
								variant="danger"
								size="sm"
								disabled={hasPositiveBalance}
								loading={closingAccount}
								onclick={handleCloseAccount}
							>
								Confirmar encerramento
							</Button>
							<Button
								variant="secondary"
								size="sm"
								disabled={closingAccount}
								onclick={() => (confirmingClose = false)}
							>
								Cancelar
							</Button>
						</div>
					</div>
				{:else}
					<div class="flex justify-start">
						<Button
							variant="danger"
							disabled={hasPositiveBalance || closingAccount}
							onclick={() => {
								closeFeedback = null;
								confirmingClose = true;
							}}
						>
							Encerrar conta
						</Button>
					</div>
				{/if}
			{/if}

			{#if closeFeedback}
				<div
					role={closeFeedback.type === 'error' ? 'alert' : 'status'}
					class="flex items-start gap-2.5 rounded-[var(--radius-md)] px-4 py-3 text-sm {closeFeedback.type === 'success'
						? 'border border-[var(--success)]/30 bg-[var(--success-soft)] text-[var(--success)]'
						: 'border border-[var(--danger)]/30 bg-[var(--danger-soft)] text-[var(--danger)]'}"
				>
					{#if closeFeedback.type === 'success'}
						<CheckCircle2 class="mt-0.5 h-4 w-4 shrink-0" />
					{:else}
						<AlertTriangle class="mt-0.5 h-4 w-4 shrink-0" />
					{/if}
					<p>{closeFeedback.message}</p>
				</div>
			{/if}
		</Card>
	{/if}
</div>
