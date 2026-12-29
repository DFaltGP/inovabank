<script lang="ts">
	import Icon from '@iconify/svelte';
	import { apiClient, ApiError } from '$lib/api/client';
	import { Badge, Button, Card, EmptyState } from '$lib/components/ui';
	import { accountStore } from '$lib/state/account.svelte';
	import { normalizeAccountStatus, type AccountStatus } from '$lib/types/api';

	let loading = $state(false);
	let loadError = $state<string | null>(null);
	let lastLoadedId = $state<string | null>(null);
	let copiedId = $state(false);

	let pendingStatus = $state<Exclude<AccountStatus, 'Encerrada'> | null>(null);
	let changingStatus = $state(false);
	let statusFeedback = $state<{ type: 'success' | 'error'; message: string } | null>(null);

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
			if (bal) accountStore.setBalance(bal);
		} catch (err) {
			loadError =
				err instanceof ApiError ? err.message : 'Não foi possível carregar os dados da conta.';
		} finally {
			loading = false;
		}
	}

	const account = $derived(accountStore.account);
	const accountStatus = $derived(account ? normalizeAccountStatus(account.status) : null);
	const currentBalance = $derived(accountStore.balance?.saldo ?? account?.balance ?? null);
	const hasPositiveBalance = $derived(currentBalance !== null && currentBalance > 0);
	const isClosed = $derived(accountStatus === 'Encerrada');

	function formatBRL(value: number): string {
		return new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(value);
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
			setTimeout(() => (copiedId = false), 2000);
		} catch {
			copiedId = false;
		}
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
			statusFeedback = { type: 'success', message: `Situação alterada para ${target}.` };
		} catch (err) {
			statusFeedback = {
				type: 'error',
				message: err instanceof ApiError ? err.message : 'Não foi possível alterar a situação.'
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
			if (account) accountStore.setAccount({ ...account, status: 'Encerrada' });
			closeFeedback = { type: 'success', message: 'Conta encerrada.' };
		} catch (err) {
			closeFeedback = {
				type: 'error',
				message: err instanceof ApiError ? err.message : 'Não foi possível encerrar a conta.'
			};
		} finally {
			closingAccount = false;
		}
	}
</script>

<svelte:head>
	<title>Configurações — InovaBank</title>
</svelte:head>

<div class="mx-auto flex w-full max-w-2xl flex-col gap-6">
	<h1 class="text-2xl font-semibold tracking-tight text-[var(--text)]">Configurações</h1>

	{#if !accountStore.accountId}
		<EmptyState
			imageSrc="/images/empty-account.jpg"
			imageAlt="Nenhuma conta conectada"
			title="Nenhuma conta conectada"
			description="Conecte uma conta existente ou abra uma nova para gerenciar os dados da empresa."
		>
			{#snippet actions()}
				<a
					href="/"
					class="inline-flex h-10 items-center justify-center rounded-lg border border-[var(--border)] px-5 text-sm font-medium text-[var(--text)] transition-colors hover:bg-[var(--surface-muted)]"
				>
					Entrar
				</a>
				<a
					href="/onboarding"
					class="inline-flex h-10 items-center justify-center rounded-lg bg-[var(--brand)] px-5 text-sm font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
				>
					Abrir conta
				</a>
			{/snippet}
		</EmptyState>
	{:else}
		{#if loadError}
			<p
				role="alert"
				class="rounded-lg border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]"
			>
				{loadError}
			</p>
		{/if}

		<!-- Dados cadastrais -->
		<Card class="flex flex-col gap-5">
			<div class="flex items-center justify-between gap-3">
				<h2 class="text-sm font-semibold text-[var(--text)]">Dados da empresa</h2>
				{#if accountStatus}
					<Badge
						variant={accountStatus === 'Ativa'
							? 'success'
							: accountStatus === 'Bloqueada'
								? 'warning'
								: 'danger'}
					>
						{accountStatus}
					</Badge>
				{/if}
			</div>

			{#if loading && !account}
				<p class="text-sm text-[var(--text-muted)]">Carregando...</p>
			{:else if account}
				<dl class="divide-y divide-[var(--border)] text-sm">
					<div class="flex justify-between gap-4 py-3">
						<dt class="text-[var(--text-muted)]">Razão social</dt>
						<dd class="font-medium text-[var(--text)]">{account.razaoSocial}</dd>
					</div>
					<div class="flex justify-between gap-4 py-3">
						<dt class="text-[var(--text-muted)]">CNPJ</dt>
						<dd class="font-medium tabular-nums text-[var(--text)]">{formatCnpj(account.cnpj)}</dd>
					</div>
					<div class="flex justify-between gap-4 py-3">
						<dt class="text-[var(--text-muted)]">Agência</dt>
						<dd class="font-medium tabular-nums text-[var(--text)]">{account.agencia}</dd>
					</div>
					<div class="flex items-center justify-between gap-4 py-3">
						<dt class="text-[var(--text-muted)]">Código da conta</dt>
						<dd class="flex items-center gap-2">
							<span class="font-mono text-xs text-[var(--text)]">{account.id.slice(0, 8)}…</span>
							<button
								type="button"
								onclick={handleCopyAccountId}
								class="inline-flex items-center gap-1 rounded px-1.5 py-1 text-xs text-[var(--text-muted)] hover:bg-[var(--surface-muted)] hover:text-[var(--text)] cursor-pointer"
							>
								<Icon
									icon={copiedId ? 'solar:check-read-linear' : 'solar:copy-linear'}
									class="h-3.5 w-3.5 {copiedId ? 'text-[var(--success)]' : ''}"
								/>
								{copiedId ? 'Copiado' : 'Copiar'}
							</button>
						</dd>
					</div>
				</dl>
			{/if}

			<div class="flex justify-end border-t border-[var(--border)] pt-4">
				<Button variant="secondary" size="sm" onclick={() => accountStore.clearAccount()}>
					<Icon icon="solar:logout-2-linear" class="h-4 w-4" />
					Sair desta conta
				</Button>
			</div>
		</Card>

		<!-- Situação -->
		<Card class="flex flex-col gap-4">
			<div>
				<h2 class="text-sm font-semibold text-[var(--text)]">Situação da conta</h2>
				<p class="mt-1 text-xs text-[var(--text-muted)]">
					Bloqueie temporariamente para pausar movimentações.
				</p>
			</div>

			{#if !isClosed}
				<div class="flex gap-2">
					<Button
						variant={accountStatus === 'Ativa' ? 'primary' : 'secondary'}
						size="sm"
						disabled={accountStatus === 'Ativa' || changingStatus}
						onclick={() => (pendingStatus = 'Ativa')}
					>
						Ativa
					</Button>
					<Button
						variant={accountStatus === 'Bloqueada' ? 'primary' : 'secondary'}
						size="sm"
						disabled={accountStatus === 'Bloqueada' || changingStatus}
						onclick={() => (pendingStatus = 'Bloqueada')}
					>
						Bloqueada
					</Button>
				</div>

				{#if pendingStatus}
					<div class="flex flex-wrap items-center justify-between gap-3 rounded-lg bg-[var(--surface-muted)] px-4 py-3 text-sm">
						<span>Alterar para <strong>{pendingStatus}</strong>?</span>
						<div class="flex gap-2">
							<Button variant="secondary" size="sm" onclick={() => (pendingStatus = null)}>
								Cancelar
							</Button>
							<Button variant="primary" size="sm" loading={changingStatus} onclick={confirmStatusChange}>
								Confirmar
							</Button>
						</div>
					</div>
				{/if}
			{/if}

			{#if statusFeedback}
				<p class="text-xs {statusFeedback.type === 'success' ? 'text-[var(--success)]' : 'text-[var(--danger)]'}">
					{statusFeedback.message}
				</p>
			{/if}
		</Card>

		<!-- Encerrar -->
		<Card class="flex flex-col gap-4">
			<div>
				<h2 class="text-sm font-semibold text-[var(--danger)]">Encerrar conta</h2>
				<p class="mt-1 text-xs text-[var(--text-muted)]">
					Ação permanente. O saldo precisa estar em R$ 0,00.
				</p>
			</div>

			{#if !isClosed && hasPositiveBalance && currentBalance !== null}
				<p class="text-xs text-[var(--warning)]">
					Saldo atual: {accountStore.hideBalance ? 'R$ ••••••' : formatBRL(currentBalance)}. Zere o saldo antes de encerrar.
				</p>
			{/if}

			{#if !isClosed}
				{#if confirmingClose}
					<div class="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm">
						<span class="text-[var(--danger)]">Confirmar encerramento permanente?</span>
						<div class="flex gap-2">
							<Button variant="secondary" size="sm" onclick={() => (confirmingClose = false)}>
								Cancelar
							</Button>
							<Button variant="danger" size="sm" loading={closingAccount} onclick={handleCloseAccount}>
								Encerrar
							</Button>
						</div>
					</div>
				{:else}
					<div>
						<Button
							variant="danger"
							size="sm"
							disabled={hasPositiveBalance}
							onclick={() => (confirmingClose = true)}
						>
							Encerrar conta
						</Button>
					</div>
				{/if}
			{/if}

			{#if closeFeedback}
				<p class="text-xs {closeFeedback.type === 'success' ? 'text-[var(--success)]' : 'text-[var(--danger)]'}">
					{closeFeedback.message}
				</p>
			{/if}
		</Card>
	{/if}
</div>
