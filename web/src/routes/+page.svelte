<script lang="ts">
	import Icon from '@iconify/svelte';
	import {
		ApiError,
		getAccountByCnpj,
		getAccountById,
		getBalance,
		getStatement
	} from '$lib/api/client';
	import { Button, Card, EmptyState, Input } from '$lib/components/ui';
	import { accountStore } from '$lib/state/account.svelte';
	import {
		normalizeAccountStatus,
		type AccountStatus,
		type StatementReadModel
	} from '$lib/types/api';

	const UUID_REGEX =
		/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

	const brlFormatter = new Intl.NumberFormat('pt-BR', {
		style: 'currency',
		currency: 'BRL'
	});

	const shortDateFormatter = new Intl.DateTimeFormat('pt-BR', {
		day: '2-digit',
		month: 'short',
		hour: '2-digit',
		minute: '2-digit'
	});

	let lookupValue = $state('');
	let connecting = $state(false);
	let connectError = $state<string | null>(null);

	let loading = $state(false);
	let loadError = $state<string | null>(null);
	let recentItems = $state<StatementReadModel[]>([]);
	let copiedId = $state(false);
	let lastLoadedId = $state<string | null>(null);

	const activeStatus = $derived<AccountStatus | null>(
		accountStore.account ? normalizeAccountStatus(accountStore.account.status) : null
	);

	const displayBalance = $derived(
		accountStore.balance?.saldo ?? accountStore.account?.balance ?? 0
	);

	function formatCurrency(value: number): string {
		return brlFormatter.format(value);
	}

	function formatCnpj(cnpj: string): string {
		const digits = cnpj.replace(/\D/g, '');
		if (digits.length !== 14) return cnpj;
		return digits.replace(/^(\d{2})(\d{3})(\d{3})(\d{4})(\d{2})$/, '$1.$2.$3/$4-$5');
	}

	function formatShortDate(iso: string): string {
		const date = new Date(iso);
		if (Number.isNaN(date.getTime())) return iso;
		return shortDateFormatter.format(date);
	}

	function isCredit(tipo: string): boolean {
		return tipo === 'Deposito' || tipo === 'TransferenciaRecebida';
	}

	function formatTypeLabel(tipo: string): string {
		switch (tipo) {
			case 'Deposito':
				return 'Depósito';
			case 'Saque':
				return 'Saque';
			case 'TransferenciaRecebida':
				return 'Transferência recebida';
			case 'TransferenciaEnviada':
				return 'Transferência enviada';
			default:
				return tipo;
		}
	}

	async function loadDashboardData(id: string): Promise<void> {
		loading = true;
		loadError = null;
		try {
			const [accountRes, balanceRes, statementRes] = await Promise.all([
				getAccountById(id),
				getBalance(id),
				getStatement(id, { pagina: 1, tamanhoPagina: 5 })
			]);
			accountStore.setAccount(accountRes);
			accountStore.setBalance(balanceRes);
			recentItems = statementRes?.items ?? [];
			lastLoadedId = id;
		} catch (err) {
			loadError =
				err instanceof ApiError
					? err.message
					: 'Não foi possível carregar os dados da conta.';
		} finally {
			loading = false;
		}
	}

	$effect(() => {
		const id = accountStore.accountId;
		if (!id) {
			recentItems = [];
			loadError = null;
			lastLoadedId = null;
			return;
		}
		if (id !== lastLoadedId && !loading) {
			loadDashboardData(id);
		}
	});

	async function handleConnectAccount(event: SubmitEvent): Promise<void> {
		event.preventDefault();
		const trimmed = lookupValue.trim();
		if (!trimmed) {
			connectError = 'Informe um CNPJ ou o número da conta.';
			return;
		}

		const isUuid = UUID_REGEX.test(trimmed);
		const digits = trimmed.replace(/\D/g, '');
		if (!isUuid && digits.length !== 14) {
			connectError = 'Digite um CNPJ com 14 números ou o código da conta.';
			return;
		}

		connecting = true;
		connectError = null;
		try {
			const account = isUuid
				? await getAccountById(trimmed)
				: await getAccountByCnpj(digits);
			accountStore.setAccount(account);
			lookupValue = '';
			await loadDashboardData(account.id);
		} catch (err) {
			connectError =
				err instanceof ApiError && err.status === 404
					? 'Nenhuma conta encontrada.'
					: err instanceof ApiError
						? err.message
						: 'Não foi possível acessar a conta.';
		} finally {
			connecting = false;
		}
	}

	async function copyAccountId(): Promise<void> {
		if (!accountStore.accountId || typeof navigator === 'undefined') return;
		try {
			await navigator.clipboard.writeText(accountStore.accountId);
			copiedId = true;
			setTimeout(() => (copiedId = false), 2000);
		} catch {
			// Ignora erro de clipboard
		}
	}
</script>

<svelte:head>
	<title>Início — InovaBank</title>
</svelte:head>

{#if !accountStore.accountId}
	<div class="mx-auto max-w-3xl py-8">
		<h1 class="text-3xl font-semibold tracking-tight text-[var(--text)]">
			Sua conta empresarial, sem burocracia.
		</h1>
		<p class="mt-2 text-sm text-[var(--text-muted)]">
			Abra sua conta ou acesse uma conta existente.
		</p>

		<div class="mt-8 grid gap-5 md:grid-cols-2">
			<div class="flex flex-col justify-between rounded-2xl border border-[var(--graphite-800)] bg-[var(--graphite-900)] p-7 text-white">
				<div>
					<Icon icon="solar:buildings-2-linear" class="h-6 w-6 text-[var(--brand)]" />
					<h2 class="mt-5 text-lg font-semibold">Abrir conta</h2>
					<p class="mt-1.5 text-sm text-neutral-400">
						Envie o documento da empresa e finalize em poucos minutos.
					</p>
				</div>
				<a
					href="/onboarding"
					class="mt-8 inline-flex h-11 w-full items-center justify-center gap-2 rounded-lg bg-[var(--brand)] px-5 text-sm font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
				>
					Começar
					<Icon icon="solar:arrow-right-linear" class="h-4 w-4" />
				</a>
			</div>

			<Card class="flex flex-col justify-between p-7">
				<div>
					<Icon icon="solar:wallet-linear" class="h-6 w-6 text-[var(--text)]" />
					<h2 class="mt-5 text-lg font-semibold text-[var(--text)]">Já tenho conta</h2>
					<form class="mt-4 flex flex-col gap-3" onsubmit={handleConnectAccount}>
						<Input
							label="CNPJ ou código da conta"
							placeholder="00.000.000/0001-00"
							bind:value={lookupValue}
							error={connectError}
							disabled={connecting}
							autocomplete="off"
						/>
						<Button type="submit" variant="secondary" size="lg" loading={connecting} class="w-full">
							Entrar
						</Button>
					</form>
				</div>
			</Card>
		</div>
	</div>
{:else}
	<div class="flex flex-col gap-8">
		{#if loadError}
			<div
				class="flex items-center justify-between gap-3 rounded-lg border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]"
				role="alert"
			>
				<span>{loadError}</span>
				<button
					type="button"
					class="text-xs font-semibold underline cursor-pointer"
					onclick={() => accountStore.accountId && loadDashboardData(accountStore.accountId)}
				>
					Tentar novamente
				</button>
			</div>
		{/if}

		<!-- Saldo -->
		<section
			aria-label="Saldo da conta"
			class="rounded-2xl border border-[var(--graphite-800)] bg-[var(--graphite-900)] p-7 text-white"
		>
			<div class="flex items-start justify-between gap-4">
				<div>
					<p class="text-sm text-neutral-400">Saldo disponível</p>
					<p class="mt-2 text-4xl font-semibold tracking-tight tabular-nums text-white">
						{#if loading && !accountStore.balance && !accountStore.account}
							<span class="inline-block h-10 w-44 animate-pulse rounded bg-[var(--graphite-800)]"></span>
						{:else if accountStore.hideBalance}
							R$ ••••••
						{:else}
							{formatCurrency(displayBalance)}
						{/if}
					</p>
					{#if accountStore.account}
						<p class="mt-2 text-xs text-neutral-500">
							{accountStore.account.razaoSocial} · Ag. {accountStore.account.agencia}
						</p>
					{/if}
				</div>

				<button
					type="button"
					onclick={() => accountStore.accountId && loadDashboardData(accountStore.accountId)}
					disabled={loading}
					aria-label="Atualizar saldo"
					class="inline-flex h-9 w-9 items-center justify-center rounded-lg border border-[var(--graphite-800)] text-neutral-400 transition-colors hover:bg-[var(--graphite-800)] hover:text-white cursor-pointer"
				>
					<Icon icon="solar:refresh-linear" class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
				</button>
			</div>

			<div class="mt-7 grid grid-cols-2 gap-2.5 sm:grid-cols-4">
				<a
					href="/transactions?type=transfer"
					class="inline-flex h-11 items-center justify-center gap-2 rounded-lg bg-[var(--brand)] px-3 text-sm font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
				>
					<Icon icon="solar:transfer-horizontal-linear" class="h-4 w-4" />
					<span>Transferir</span>
				</a>
				<a
					href="/transactions?type=deposit"
					class="inline-flex h-11 items-center justify-center gap-2 rounded-lg bg-[var(--graphite-800)] px-3 text-sm font-medium text-white transition-colors hover:bg-[var(--graphite-700)]"
				>
					<Icon icon="solar:arrow-left-down-linear" class="h-4 w-4 text-[var(--brand)]" />
					<span>Depositar</span>
				</a>
				<a
					href="/transactions?type=withdraw"
					class="inline-flex h-11 items-center justify-center gap-2 rounded-lg bg-[var(--graphite-800)] px-3 text-sm font-medium text-white transition-colors hover:bg-[var(--graphite-700)]"
				>
					<Icon icon="solar:arrow-right-up-linear" class="h-4 w-4 text-neutral-300" />
					<span>Sacar</span>
				</a>
				<a
					href="/statement"
					class="inline-flex h-11 items-center justify-center gap-2 rounded-lg border border-[var(--graphite-800)] px-3 text-sm font-medium text-neutral-200 transition-colors hover:bg-[var(--graphite-800)] hover:text-white"
				>
					<Icon icon="solar:document-text-linear" class="h-4 w-4" />
					<span>Extrato</span>
				</a>
			</div>
		</section>

		<div class="grid gap-6 lg:grid-cols-3">
			<!-- Últimas movimentações -->
			<Card class="lg:col-span-2" padded={false}>
				<div class="flex items-center justify-between border-b border-[var(--border)] px-6 py-4">
					<h2 class="text-sm font-semibold text-[var(--text)]">Últimas movimentações</h2>
					<a href="/statement" class="text-xs font-medium text-[var(--text-muted)] hover:text-[var(--text)]">
						Ver extrato
					</a>
				</div>

				{#if loading && recentItems.length === 0}
					<div class="divide-y divide-[var(--border)] px-6">
						{#each [1, 2, 3] as _}
							<div class="flex items-center justify-between py-4">
								<div class="h-4 w-44 animate-pulse rounded bg-[var(--surface-muted)]"></div>
								<div class="h-4 w-20 animate-pulse rounded bg-[var(--surface-muted)]"></div>
							</div>
						{/each}
					</div>
				{:else if recentItems.length === 0}
					<EmptyState
						compact
						imageSrc="/images/empty-statement.jpg"
						imageAlt="Sem movimentações"
						title="Nenhuma movimentação ainda"
						description="Quando você depositar ou transferir, seus lançamentos aparecerão aqui."
					>
						{#snippet actions()}
							<a
								href="/transactions?type=deposit"
								class="inline-flex h-9 items-center justify-center rounded-lg bg-[var(--brand)] px-4 text-xs font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
							>
								Fazer depósito
							</a>
						{/snippet}
					</EmptyState>
				{:else}
					<ul class="divide-y divide-[var(--border)]">
						{#each recentItems as item (item.id)}
							<li class="flex items-center justify-between gap-4 px-6 py-4">
								<div class="min-w-0">
									<p class="truncate text-sm font-medium text-[var(--text)]">
										{item.descricao || formatTypeLabel(item.tipo)}
									</p>
									<p class="mt-0.5 text-xs text-[var(--text-muted)]">
										{item.category || 'Outros'} · {formatShortDate(item.data)}
									</p>
								</div>
								<p
									class="shrink-0 text-sm font-semibold tabular-nums {isCredit(item.tipo)
										? 'text-[var(--success)]'
										: 'text-[var(--text)]'}"
								>
									{#if accountStore.hideBalance}
										R$ ••••
									{:else}
										{isCredit(item.tipo) ? '+' : '-'} {formatCurrency(Math.abs(item.valor))}
									{/if}
								</p>
							</li>
						{/each}
					</ul>
				{/if}
			</Card>

			<!-- Dados rápidos -->
			<Card class="flex flex-col justify-between gap-6">
				<div>
					<h2 class="text-sm font-semibold text-[var(--text)]">Conta</h2>
					{#if accountStore.account}
						<dl class="mt-4 space-y-3 text-sm">
							<div class="flex items-center justify-between">
								<dt class="text-[var(--text-muted)]">Situação</dt>
								<dd class="font-medium text-[var(--text)]">{activeStatus ?? '—'}</dd>
							</div>
							<div class="flex items-center justify-between">
								<dt class="text-[var(--text-muted)]">Agência</dt>
								<dd class="font-medium tabular-nums text-[var(--text)]">{accountStore.account.agencia}</dd>
							</div>
							<div class="flex items-center justify-between">
								<dt class="text-[var(--text-muted)]">CNPJ</dt>
								<dd class="font-medium tabular-nums text-[var(--text)]">
									{formatCnpj(accountStore.account.cnpj)}
								</dd>
							</div>
							<div class="flex items-center justify-between">
								<dt class="text-[var(--text-muted)]">Código</dt>
								<dd class="flex items-center gap-1">
									<span class="font-mono text-xs text-[var(--text)]">
										{accountStore.account.id.slice(0, 8)}…
									</span>
									<button
										type="button"
										onclick={copyAccountId}
										class="rounded p-1 text-[var(--text-muted)] hover:bg-[var(--surface-muted)] hover:text-[var(--text)] cursor-pointer"
										aria-label="Copiar código"
									>
										<Icon
											icon={copiedId ? 'solar:check-read-linear' : 'solar:copy-linear'}
											class="h-3.5 w-3.5 {copiedId ? 'text-[var(--success)]' : ''}"
										/>
									</button>
								</dd>
							</div>
						</dl>
					{/if}
				</div>

				<div class="flex flex-col gap-2 border-t border-[var(--border)] pt-4">
					<a
						href="/settings"
						class="inline-flex h-9 w-full items-center justify-center rounded-lg border border-[var(--border)] text-xs font-medium text-[var(--text)] transition-colors hover:bg-[var(--surface-muted)]"
					>
						Configurações
					</a>
					<button
						type="button"
						onclick={() => accountStore.clearAccount()}
						class="text-xs text-[var(--text-muted)] hover:text-[var(--text)] cursor-pointer"
					>
						Trocar de conta
					</button>
				</div>
			</Card>
		</div>
	</div>
{/if}
