<script lang="ts">
	import Icon from '@iconify/svelte';
	import { ApiError, getStatement } from '$lib/api/client';
	import { Button, Card, EmptyState } from '$lib/components/ui';
	import { accountStore } from '$lib/state/account.svelte';
	import type { PagedResult, StatementReadModel } from '$lib/types/api';

	const PAGE_SIZE = 10;

	const typeChips = [
		{ value: '', label: 'Todos' },
		{ value: 'Deposito', label: 'Depósito' },
		{ value: 'Saque', label: 'Saque' },
		{ value: 'Transferencia', label: 'Transferência' }
	] as const;

	const brlFormatter = new Intl.NumberFormat('pt-BR', {
		style: 'currency',
		currency: 'BRL'
	});

	const dateTimeFormatter = new Intl.DateTimeFormat('pt-BR', {
		day: '2-digit',
		month: '2-digit',
		year: 'numeric',
		hour: '2-digit',
		minute: '2-digit'
	});

	let selectedType = $state('');
	let startDate = $state('');
	let endDate = $state('');
	let searchQuery = $state('');
	let currentPage = $state(1);

	let loading = $state(false);
	let error = $state<string | null>(null);
	let result = $state<PagedResult<StatementReadModel> | null>(null);
	let activeFetchKey = $state('');

	const hasAnyFilter = $derived(Boolean(selectedType || startDate || endDate || searchQuery.trim()));

	function normalizeText(value: string): string {
		return value
			.normalize('NFD')
			.replace(/[\u0300-\u036f]/g, '')
			.toLowerCase();
	}

	const filteredItems = $derived.by(() => {
		const items = result?.items ?? [];
		const q = normalizeText(searchQuery.trim());
		if (!q) return items;
		return items.filter((item) => {
			const desc = normalizeText(item.descricao ?? '');
			const cat = normalizeText(item.category ?? 'Outros');
			return desc.includes(q) || cat.includes(q);
		});
	});

	const totalRecords = $derived(result?.totalRegistros ?? 0);
	const totalPages = $derived(Math.max(1, result?.totalPaginas ?? 1));
	const canPrev = $derived(result?.temPaginaAnterior ?? currentPage > 1);
	const canNext = $derived(result?.temProximaPagina ?? currentPage < totalPages);

	function formatCurrency(value: number): string {
		return brlFormatter.format(value);
	}

	function formatDateTime(iso: string): string {
		const date = new Date(iso);
		if (Number.isNaN(date.getTime())) return iso;
		return dateTimeFormatter.format(date);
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
				return 'Entrada';
			case 'TransferenciaEnviada':
				return 'Saída';
			default:
				return tipo;
		}
	}

	async function fetchStatement(
		accountId: string,
		tipo: string,
		inicio: string,
		fim: string,
		page: number,
		force = false
	): Promise<void> {
		const key = `${accountId}|${tipo}|${inicio}|${fim}|${page}`;
		if (!force && key === activeFetchKey) return;
		activeFetchKey = key;

		loading = true;
		error = null;
		try {
			result = await getStatement(accountId, {
				tipo: tipo || undefined,
				dataInicio: inicio ? `${inicio}T00:00:00Z` : undefined,
				dataFim: fim ? `${fim}T23:59:59Z` : undefined,
				pagina: page,
				tamanhoPagina: PAGE_SIZE
			});
		} catch (err) {
			error = err instanceof ApiError ? err.message : 'Não foi possível carregar o extrato.';
		} finally {
			loading = false;
		}
	}

	$effect(() => {
		const accountId = accountStore.accountId;
		if (!accountId) {
			result = null;
			activeFetchKey = '';
			return;
		}
		fetchStatement(accountId, selectedType, startDate, endDate, currentPage);
	});

	function clearFilters(): void {
		selectedType = '';
		startDate = '';
		endDate = '';
		searchQuery = '';
		currentPage = 1;
	}
</script>

<svelte:head>
	<title>Extrato — InovaBank</title>
</svelte:head>

{#if !accountStore.accountId}
	<EmptyState
		imageSrc="/images/empty-account.jpg"
		imageAlt="Nenhuma conta conectada"
		title="Nenhuma conta conectada"
		description="Conecte uma conta existente ou abra uma nova para acompanhar seu extrato."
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
	<div class="flex flex-col gap-6">
		<div class="flex flex-wrap items-center justify-between gap-3">
			<h1 class="text-2xl font-semibold tracking-tight text-[var(--text)]">Extrato</h1>
			<a
				href="/transactions"
				class="inline-flex h-9 items-center justify-center rounded-lg bg-[var(--brand)] px-4 text-xs font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
			>
				Nova movimentação
			</a>
		</div>

		<!-- Filtros -->
		<div class="flex flex-col gap-3">
			<div class="flex flex-wrap items-center justify-between gap-3">
				<div class="flex flex-wrap gap-1.5" role="group" aria-label="Filtrar por tipo">
					{#each typeChips as chip}
						<button
							type="button"
							onclick={() => {
								selectedType = chip.value;
								currentPage = 1;
							}}
							aria-pressed={selectedType === chip.value}
							class="h-8 rounded-full px-3.5 text-xs font-medium transition-colors cursor-pointer {selectedType === chip.value
								? 'bg-[var(--graphite-900)] text-white dark:bg-[var(--brand)] dark:text-[var(--brand-contrast)]'
								: 'border border-[var(--border)] bg-[var(--surface)] text-[var(--text-muted)] hover:text-[var(--text)]'}"
						>
							{chip.label}
						</button>
					{/each}
				</div>

				{#if hasAnyFilter}
					<button
						type="button"
						onclick={clearFilters}
						class="text-xs font-medium text-[var(--text-muted)] hover:text-[var(--text)] cursor-pointer"
					>
						Limpar filtros
					</button>
				{/if}
			</div>

			<div class="grid gap-3 md:grid-cols-12">
				<div class="relative md:col-span-6">
					<Icon
						icon="solar:magnifer-linear"
						class="pointer-events-none absolute top-1/2 left-3 h-4 w-4 -translate-y-1/2 text-[var(--text-muted)]"
					/>
					<input
						type="search"
						bind:value={searchQuery}
						placeholder="Buscar por descrição ou categoria"
						aria-label="Buscar por descrição ou categoria"
						class="h-10 w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] pr-3 pl-9 text-sm text-[var(--text)] placeholder:text-[var(--text-muted)]/70 focus:border-[var(--text)] focus:outline-none"
					/>
				</div>
				<div class="md:col-span-3">
					<input
						type="date"
						bind:value={startDate}
						onchange={() => (currentPage = 1)}
						aria-label="Data inicial"
						class="h-10 w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 text-sm text-[var(--text)] focus:border-[var(--text)] focus:outline-none"
					/>
				</div>
				<div class="md:col-span-3">
					<input
						type="date"
						bind:value={endDate}
						onchange={() => (currentPage = 1)}
						aria-label="Data final"
						class="h-10 w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 text-sm text-[var(--text)] focus:border-[var(--text)] focus:outline-none"
					/>
				</div>
			</div>
		</div>

		{#if error}
			<div
				class="flex items-center justify-between rounded-lg border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]"
				role="alert"
			>
				<span>{error}</span>
				<button
					type="button"
					class="text-xs font-semibold underline cursor-pointer"
					onclick={() =>
						accountStore.accountId &&
						fetchStatement(accountStore.accountId, selectedType, startDate, endDate, currentPage, true)}
				>
					Tentar novamente
				</button>
			</div>
		{/if}

		{#if loading && !result}
			<Card padded={false} class="overflow-hidden">
				<div class="divide-y divide-[var(--border)] px-6">
					{#each [1, 2, 3, 4, 5] as _}
						<div class="flex items-center justify-between py-4">
							<div class="h-4 w-52 animate-pulse rounded bg-[var(--surface-muted)]"></div>
							<div class="h-4 w-24 animate-pulse rounded bg-[var(--surface-muted)]"></div>
						</div>
					{/each}
				</div>
			</Card>
		{:else if filteredItems.length === 0}
			<EmptyState
				imageSrc={hasAnyFilter ? '/images/empty-search.jpg' : '/images/empty-statement.jpg'}
				imageAlt={hasAnyFilter ? 'Nenhum resultado' : 'Extrato vazio'}
				title={hasAnyFilter ? 'Nenhum lançamento encontrado' : 'Seu extrato ainda está vazio'}
				description={hasAnyFilter
					? 'Tente ajustar a busca ou remover alguns filtros para ver outros lançamentos.'
					: 'Assim que você fizer um depósito, saque ou transferência, tudo aparecerá aqui.'}
			>
				{#snippet actions()}
					{#if hasAnyFilter}
						<Button variant="secondary" size="sm" onclick={clearFilters}>
							Limpar filtros
						</Button>
					{:else}
						<a
							href="/transactions?type=deposit"
							class="inline-flex h-9 items-center justify-center rounded-lg bg-[var(--brand)] px-4 text-xs font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
						>
							Fazer depósito
						</a>
					{/if}
				{/snippet}
			</EmptyState>
		{:else}
			<Card padded={false} class="overflow-hidden">
				<div class="hidden overflow-x-auto md:block">
					<table class="w-full text-left text-sm">
						<thead>
							<tr class="border-b border-[var(--border)] text-xs font-medium text-[var(--text-muted)]">
								<th class="px-6 py-3.5">Data</th>
								<th class="px-6 py-3.5">Descrição</th>
								<th class="px-6 py-3.5">Categoria</th>
								<th class="px-6 py-3.5 text-right">Valor</th>
							</tr>
						</thead>
						<tbody class="divide-y divide-[var(--border)]">
							{#each filteredItems as item (item.id)}
								<tr class="transition-colors hover:bg-[var(--surface-muted)]/40">
									<td class="whitespace-nowrap px-6 py-4 text-xs tabular-nums text-[var(--text-muted)]">
										{formatDateTime(item.data)}
									</td>
									<td class="px-6 py-4 font-medium text-[var(--text)]">
										{item.descricao || formatTypeLabel(item.tipo)}
									</td>
									<td class="whitespace-nowrap px-6 py-4 text-xs text-[var(--text-muted)]">
										{item.category || 'Outros'}
									</td>
									<td
										class="whitespace-nowrap px-6 py-4 text-right font-semibold tabular-nums {isCredit(item.tipo)
											? 'text-[var(--success)]'
											: 'text-[var(--text)]'}"
									>
										{#if accountStore.hideBalance}
											R$ ••••
										{:else}
											{isCredit(item.tipo) ? '+' : '-'} {formatCurrency(Math.abs(item.valor))}
										{/if}
									</td>
								</tr>
							{/each}
						</tbody>
					</table>
				</div>

				<ul class="divide-y divide-[var(--border)] md:hidden">
					{#each filteredItems as item (item.id)}
						<li class="flex items-start justify-between gap-3 px-4 py-4">
							<div class="min-w-0">
								<p class="truncate text-sm font-medium text-[var(--text)]">
									{item.descricao || formatTypeLabel(item.tipo)}
								</p>
								<p class="mt-0.5 text-xs text-[var(--text-muted)]">
									{item.category || 'Outros'} · {formatDateTime(item.data)}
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
				{#if result && totalRecords > 0}
					<div class="flex items-center justify-between gap-3 border-t border-[var(--border)] px-6 py-3.5">
						<p class="text-xs text-[var(--text-muted)]">
							Página {currentPage} de {totalPages} · {totalRecords} registros
						</p>
						<div class="flex gap-2">
							<Button
								variant="secondary"
								size="sm"
								disabled={!canPrev || loading}
								onclick={() => (currentPage = Math.max(1, currentPage - 1))}
							>
								<Icon icon="solar:alt-arrow-left-linear" class="h-4 w-4" />
								Anterior
							</Button>
							<Button
								variant="secondary"
								size="sm"
								disabled={!canNext || loading}
								onclick={() => (currentPage = Math.min(totalPages, currentPage + 1))}
							>
								Próxima
								<Icon icon="solar:alt-arrow-right-linear" class="h-4 w-4" />
							</Button>
						</div>
					</div>
				{/if}
			</Card>
		{/if}
	</div>
{/if}
