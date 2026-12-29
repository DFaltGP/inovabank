<script lang="ts">
	import {
		AlertCircle,
		ArrowDownLeft,
		ArrowLeftRight,
		ArrowUpRight,
		Building2,
		CheckCircle2,
		Copy,
		Check,
		FileText,
		RefreshCw,
		Settings,
		ShieldAlert,
		Sparkles,
		Wallet
	} from 'lucide-svelte';
	import {
		ApiError,
		getAccountByCnpj,
		getAccountById,
		getBalance,
		getStatement
	} from '$lib/api/client';
	import { Badge, Button, Card, Input } from '$lib/components/ui';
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

	// Connect existing account form
	let lookupValue = $state('');
	let connecting = $state(false);
	let connectError = $state<string | null>(null);

	// Dashboard loading state
	let loading = $state(false);
	let loadError = $state<string | null>(null);
	let recentItems = $state<StatementReadModel[]>([]);
	let copiedId = $state(false);
	let lastLoadedId = $state<string | null>(null);

	const activeStatus = $derived<AccountStatus | null>(
		accountStore.account ? normalizeAccountStatus(accountStore.account.status) : null
	);

	const statusBadgeVariant = $derived(
		activeStatus === 'Ativa'
			? 'success'
			: activeStatus === 'Bloqueada'
				? 'warning'
				: 'neutral'
	);

	const statusDescription = $derived(
		activeStatus === 'Ativa'
			? 'Sua conta está operando normalmente para depósitos, saques e transferências.'
			: activeStatus === 'Bloqueada'
				? 'Conta temporariamente bloqueada para novas movimentações.'
				: 'Esta conta foi encerrada e está disponível apenas para consulta.'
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

	function categoryBadgeClasses(category: string): string {
		const key = category.trim().toLowerCase();
		if (key.includes('aliment'))
			return 'bg-amber-500/12 text-amber-700 dark:text-amber-300 border-amber-500/20';
		if (key.includes('transport'))
			return 'bg-sky-500/12 text-sky-700 dark:text-sky-300 border-sky-500/20';
		if (key.includes('fornecedor'))
			return 'bg-indigo-500/12 text-indigo-700 dark:text-indigo-300 border-indigo-500/20';
		if (key.includes('servi'))
			return 'bg-violet-500/12 text-violet-700 dark:text-violet-300 border-violet-500/20';
		if (key.includes('impost'))
			return 'bg-rose-500/12 text-rose-700 dark:text-rose-300 border-rose-500/20';
		if (key.includes('sal'))
			return 'bg-emerald-500/12 text-emerald-700 dark:text-emerald-300 border-emerald-500/20';
		if (key.includes('transfer'))
			return 'bg-teal-500/12 text-teal-700 dark:text-teal-300 border-teal-500/20';
		return 'bg-[var(--surface-muted)] text-[var(--text-muted)] border-[var(--border)]';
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
			if (err instanceof ApiError) {
				loadError = err.message;
			} else {
				loadError = 'Não foi possível carregar os dados da conta. Tente novamente.';
			}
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
			connectError = 'Informe um CNPJ ou o ID da conta.';
			return;
		}

		const isUuid = UUID_REGEX.test(trimmed);
		const digits = trimmed.replace(/\D/g, '');

		if (!isUuid && digits.length !== 14) {
			connectError = 'Digite um CNPJ válido (14 dígitos) ou um ID de conta válido.';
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
			if (err instanceof ApiError) {
				connectError =
					err.status === 404
						? 'Nenhuma conta encontrada com os dados informados.'
						: err.message;
			} else {
				connectError = 'Erro ao conectar à conta. Verifique sua conexão e tente novamente.';
			}
		} finally {
			connecting = false;
		}
	}

	async function copyAccountId(): Promise<void> {
		if (!accountStore.accountId || typeof navigator === 'undefined') return;
		try {
			await navigator.clipboard.writeText(accountStore.accountId);
			copiedId = true;
			setTimeout(() => {
				copiedId = false;
			}, 2000);
		} catch {
			// Ignora falha de área de transferência
		}
	}
</script>

<svelte:head>
	<title>Início — InovaBank PJ</title>
</svelte:head>

{#if !accountStore.accountId}
	<!-- Welcome / Onboarding state -->
	<div class="mx-auto max-w-4xl py-4 sm:py-8">
		<div class="mb-8">
			<span
				class="inline-flex items-center gap-1.5 rounded-full bg-[var(--brand-soft)] px-3 py-1 text-xs font-semibold text-[var(--brand-text)]"
			>
				<Sparkles class="h-3.5 w-3.5" />
				Conta PJ sem complicação
			</span>
			<h1 class="mt-4 text-3xl font-bold tracking-tight text-[var(--text)] sm:text-4xl">
				Bem-vindo ao InovaBank PJ
			</h1>
			<p class="mt-2 max-w-2xl text-base text-[var(--text-muted)]">
				Abra sua conta empresarial com validação inteligente de documentos ou conecte uma conta
				já existente para acompanhar saldo e extrato categorizado por IA.
			</p>
		</div>

		<div class="grid gap-5 md:grid-cols-2">
			<!-- Open new account CTA -->
			<Card class="flex flex-col justify-between border-[var(--border)] bg-[#111827] text-white">
				<div>
					<div
						class="flex h-11 w-11 items-center justify-center rounded-[var(--radius-md)] bg-[var(--brand)] text-[var(--brand-contrast)]"
					>
						<Building2 class="h-5 w-5" />
					</div>
					<h2 class="mt-5 text-xl font-semibold text-white">Ainda não tem conta?</h2>
					<p class="mt-2 text-sm leading-relaxed text-zinc-300">
						Envie o contrato social ou cartão CNPJ, nossa IA valida na hora e sua conta PJ fica
						pronta em poucos minutos.
					</p>
				</div>

				<div class="mt-6">
					<a
						href="/onboarding"
						class="inline-flex h-11 w-full items-center justify-center gap-2 rounded-[var(--radius-md)] bg-[var(--brand)] px-5 text-sm font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
					>
						Abrir conta PJ
						<ArrowUpRight class="h-4 w-4" />
					</a>
				</div>
			</Card>

			<!-- Connect existing account -->
			<Card class="flex flex-col justify-between">
				<div>
					<div
						class="flex h-11 w-11 items-center justify-center rounded-[var(--radius-md)] bg-[var(--surface-muted)] text-[var(--text)]"
					>
						<Wallet class="h-5 w-5" />
					</div>
					<h2 class="mt-5 text-xl font-semibold text-[var(--text)]">Já possui conta?</h2>
					<p class="mt-2 text-sm text-[var(--text-muted)]">
						Informe seu CNPJ ou o ID da conta para acessar o painel financeiro.
					</p>

					<form class="mt-5 flex flex-col gap-3" onsubmit={handleConnectAccount}>
						<Input
							label="CNPJ ou ID da conta"
							placeholder="00.000.000/0001-00 ou UUID"
							bind:value={lookupValue}
							error={connectError}
							disabled={connecting}
							autocomplete="off"
						/>
						<Button type="submit" variant="secondary" size="lg" loading={connecting} class="w-full">
							Conectar conta
						</Button>
					</form>
				</div>
			</Card>
		</div>
	</div>
{:else}
	<!-- Active Account Dashboard -->
	<div class="flex flex-col gap-6">
		<!-- Header row -->
		<div class="flex flex-wrap items-center justify-between gap-3">
			<div>
				<h1 class="text-2xl font-bold tracking-tight text-[var(--text)]">Visão geral</h1>
				<p class="text-sm text-[var(--text-muted)]">
					Acompanhe seu saldo e as últimas movimentações da empresa.
				</p>
			</div>

			<Button
				variant="secondary"
				size="sm"
				loading={loading}
				onclick={() => accountStore.accountId && loadDashboardData(accountStore.accountId)}
			>
				<RefreshCw class="h-3.5 w-3.5" />
				Atualizar
			</Button>
		</div>

		{#if loadError}
			<div
				class="flex flex-wrap items-center justify-between gap-3 rounded-[var(--radius-md)] border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]"
				role="alert"
			>
				<div class="flex items-center gap-2">
					<AlertCircle class="h-4 w-4 shrink-0" />
					<span>{loadError}</span>
				</div>
				<Button
					variant="secondary"
					size="sm"
					onclick={() => accountStore.accountId && loadDashboardData(accountStore.accountId)}
				>
					Tentar novamente
				</Button>
			</div>
		{/if}

		<!-- Hero BalanceCard -->
		<section
			aria-label="Saldo da conta"
			class="rounded-[var(--radius-lg)] bg-[#111827] p-6 text-white shadow-[var(--shadow-card)] sm:p-7"
		>
			<div class="flex flex-wrap items-start justify-between gap-4">
				<div>
					<div class="flex flex-wrap items-center gap-2.5">
						<span class="text-sm font-medium text-zinc-400">Saldo disponível</span>
						{#if activeStatus}
							<span
								class="inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-medium {activeStatus ===
								'Ativa'
									? 'bg-[#51cb20]/15 text-[#7ae54f]'
									: activeStatus === 'Bloqueada'
										? 'bg-amber-400/15 text-amber-300'
										: 'bg-zinc-700 text-zinc-300'}"
							>
								<span
									class="h-1.5 w-1.5 rounded-full {activeStatus === 'Ativa'
										? 'bg-[#51cb20]'
										: activeStatus === 'Bloqueada'
											? 'bg-amber-400'
											: 'bg-zinc-400'}"
									aria-hidden="true"
								></span>
								{activeStatus}
							</span>
						{/if}
					</div>

					<p
						class="mt-2 text-3xl font-bold tracking-tight text-white tabular-nums sm:text-4xl"
						data-testid="balance-value"
					>
						{#if loading && !accountStore.balance && !accountStore.account}
							<span class="inline-block h-10 w-48 animate-pulse rounded-md bg-zinc-800"></span>
						{:else if accountStore.hideBalance}
							R$ ••••••
						{:else}
							{formatCurrency(displayBalance)}
						{/if}
					</p>

					{#if accountStore.account}
						<p class="mt-2 text-xs text-zinc-400">
							{accountStore.account.razaoSocial} · Agência {accountStore.account.agencia}
						</p>
					{/if}
				</div>

				<div
					class="hidden h-11 w-11 items-center justify-center rounded-full bg-white/5 text-[#51cb20] sm:flex"
					aria-hidden="true"
				>
					<Wallet class="h-5 w-5" />
				</div>
			</div>

			<!-- 4 Quick Action Buttons -->
			<div class="mt-6 grid grid-cols-2 gap-2.5 sm:grid-cols-4">
				<a
					href="/transactions?type=transfer"
					class="inline-flex h-11 items-center justify-center gap-2 rounded-[var(--radius-sm)] bg-[#51cb20] px-3 text-sm font-semibold text-[#111827] transition-colors hover:bg-[#45b01a]"
				>
					<ArrowLeftRight class="h-4 w-4 shrink-0" />
					<span>Transferir</span>
				</a>

				<a
					href="/transactions?type=deposit"
					class="inline-flex h-11 items-center justify-center gap-2 rounded-[var(--radius-sm)] bg-white/10 px-3 text-sm font-medium text-white transition-colors hover:bg-white/15"
				>
					<ArrowDownLeft class="h-4 w-4 shrink-0 text-[#7ae54f]" />
					<span>Depositar</span>
				</a>

				<a
					href="/transactions?type=withdraw"
					class="inline-flex h-11 items-center justify-center gap-2 rounded-[var(--radius-sm)] bg-white/10 px-3 text-sm font-medium text-white transition-colors hover:bg-white/15"
				>
					<ArrowUpRight class="h-4 w-4 shrink-0 text-zinc-300" />
					<span>Sacar</span>
				</a>

				<a
					href="/statement"
					class="inline-flex h-11 items-center justify-center gap-2 rounded-[var(--radius-sm)] border border-white/15 bg-transparent px-3 text-sm font-medium text-zinc-200 transition-colors hover:bg-white/10 hover:text-white"
				>
					<FileText class="h-4 w-4 shrink-0" />
					<span>Ver Extrato</span>
				</a>
			</div>
		</section>

		<!-- Side-by-side grid -->
		<div class="grid gap-5 lg:grid-cols-3">
			<!-- Recent transactions -->
			<Card class="lg:col-span-2" padded={false}>
				<div
					class="flex items-center justify-between border-b border-[var(--border)] px-5 py-4 sm:px-6"
				>
					<div>
						<h2 class="text-base font-semibold text-[var(--text)]">Últimas movimentações</h2>
						<p class="text-xs text-[var(--text-muted)]">
							Categorizadas automaticamente com IA
						</p>
					</div>
					<a
						href="/statement"
						class="text-xs font-semibold text-[var(--brand-text)] hover:underline"
					>
						Ver tudo
					</a>
				</div>

				{#if loading && recentItems.length === 0}
					<div class="divide-y divide-[var(--border)] px-5 sm:px-6">
						{#each [1, 2, 3, 4] as _}
							<div class="flex items-center justify-between gap-4 py-4">
								<div class="flex items-center gap-3">
									<div class="h-9 w-9 animate-pulse rounded-full bg-[var(--surface-muted)]"></div>
									<div class="space-y-2">
										<div class="h-3.5 w-40 animate-pulse rounded bg-[var(--surface-muted)]"></div>
										<div class="h-3 w-24 animate-pulse rounded bg-[var(--surface-muted)]"></div>
									</div>
								</div>
								<div class="h-4 w-20 animate-pulse rounded bg-[var(--surface-muted)]"></div>
							</div>
						{/each}
					</div>
				{:else if recentItems.length === 0}
					<div class="flex flex-col items-center justify-center px-6 py-12 text-center">
						<div
							class="flex h-12 w-12 items-center justify-center rounded-full bg-[var(--surface-muted)] text-[var(--text-muted)]"
						>
							<FileText class="h-5 w-5" />
						</div>
						<p class="mt-3 text-sm font-medium text-[var(--text)]">
							Nenhuma movimentação ainda
						</p>
						<p class="mt-1 max-w-xs text-xs text-[var(--text-muted)]">
							Faça seu primeiro depósito ou transferência para acompanhar o extrato aqui.
						</p>
						<a
							href="/transactions?type=deposit"
							class="mt-4 inline-flex h-9 items-center justify-center rounded-[var(--radius-sm)] bg-[var(--brand)] px-4 text-xs font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
						>
							Fazer depósito
						</a>
					</div>
				{:else}
					<ul class="divide-y divide-[var(--border)]">
						{#each recentItems as item (item.id)}
							{@const credit = isCredit(item.tipo)}
							<li
								class="flex items-center justify-between gap-3 px-5 py-3.5 transition-colors hover:bg-[var(--surface-muted)]/50 sm:px-6"
							>
								<div class="flex min-w-0 items-center gap-3">
									<div
										class="flex h-9 w-9 shrink-0 items-center justify-center rounded-full {credit
											? 'bg-[var(--brand-soft)] text-[var(--brand-text)]'
											: 'bg-[var(--surface-muted)] text-[var(--text-muted)]'}"
									>
										{#if credit}
											<ArrowDownLeft class="h-4 w-4" />
										{:else}
											<ArrowUpRight class="h-4 w-4" />
										{/if}
									</div>

									<div class="min-w-0">
										<p class="truncate text-sm font-medium text-[var(--text)]">
											{item.descricao || formatTypeLabel(item.tipo)}
										</p>
										<div class="mt-0.5 flex flex-wrap items-center gap-2">
											<span
												class="inline-flex items-center rounded-full border px-2 py-0.5 text-[11px] font-medium {categoryBadgeClasses(
													item.category || 'Outros'
												)}"
											>
												{item.category || 'Outros'}
											</span>
											<span class="text-xs text-[var(--text-muted)]">
												{formatShortDate(item.data)}
											</span>
										</div>
									</div>
								</div>

								<div class="shrink-0 text-right">
									<p
										class="text-sm font-semibold tabular-nums {credit
											? 'text-[var(--success)]'
											: 'text-[var(--text)]'}"
									>
										{#if accountStore.hideBalance}
											R$ ••••
										{:else}
											{credit ? '+' : '-'} {formatCurrency(Math.abs(item.valor))}
										{/if}
									</p>
									<p class="hidden text-[11px] text-[var(--text-muted)] sm:block">
										{formatTypeLabel(item.tipo)}
									</p>
								</div>
							</li>
						{/each}
					</ul>
				{/if}
			</Card>

			<!-- Account Summary / Health card -->
			<Card class="flex flex-col justify-between gap-5">
				<div>
					<div class="flex items-center justify-between gap-2">
						<h2 class="text-base font-semibold text-[var(--text)]">Saúde da conta</h2>
						{#if activeStatus}
							<Badge variant={statusBadgeVariant}>{activeStatus}</Badge>
						{/if}
					</div>

					<div
						class="mt-4 flex items-start gap-2.5 rounded-[var(--radius-md)] bg-[var(--surface-muted)] p-3"
					>
						{#if activeStatus === 'Ativa'}
							<CheckCircle2 class="mt-0.5 h-4 w-4 shrink-0 text-[var(--success)]" />
						{:else}
							<ShieldAlert class="mt-0.5 h-4 w-4 shrink-0 text-[var(--warning)]" />
						{/if}
						<p class="text-xs leading-relaxed text-[var(--text-muted)]">
							{statusDescription}
						</p>
					</div>

					{#if accountStore.account}
						<dl class="mt-5 space-y-3 text-sm">
							<div class="flex items-center justify-between gap-2">
								<dt class="text-[var(--text-muted)]">Agência</dt>
								<dd class="font-medium text-[var(--text)]">{accountStore.account.agencia}</dd>
							</div>
							<div class="flex items-center justify-between gap-2">
								<dt class="text-[var(--text-muted)]">CNPJ</dt>
								<dd class="font-medium text-[var(--text)] tabular-nums">
									{formatCnpj(accountStore.account.cnpj)}
								</dd>
							</div>
							<div class="flex items-center justify-between gap-2">
								<dt class="text-[var(--text-muted)]">ID da conta</dt>
								<dd class="flex items-center gap-1.5">
									<span class="font-mono text-xs text-[var(--text)]">
										{accountStore.account.id.slice(0, 8)}…
									</span>
									<button
										type="button"
										onclick={copyAccountId}
										class="rounded p-1 text-[var(--text-muted)] transition-colors hover:bg-[var(--surface-muted)] hover:text-[var(--text)] cursor-pointer"
										aria-label="Copiar ID da conta"
										title="Copiar ID da conta"
									>
										{#if copiedId}
											<Check class="h-3.5 w-3.5 text-[var(--success)]" />
										{:else}
											<Copy class="h-3.5 w-3.5" />
										{/if}
									</button>
								</dd>
							</div>
						</dl>
					{/if}
				</div>

				<div class="flex flex-col gap-2 border-t border-[var(--border)] pt-4">
					<a
						href="/settings"
						class="inline-flex h-10 w-full items-center justify-center gap-2 rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface)] px-4 text-sm font-medium text-[var(--text)] transition-colors hover:bg-[var(--surface-muted)]"
					>
						<Settings class="h-4 w-4 text-[var(--text-muted)]" />
						Gerenciar conta
					</a>
					<button
						type="button"
						onclick={() => accountStore.clearAccount()}
						class="text-xs font-medium text-[var(--text-muted)] transition-colors hover:text-[var(--text)] cursor-pointer"
					>
						Trocar de conta
					</button>
				</div>
			</Card>
		</div>
	</div>
{/if}
