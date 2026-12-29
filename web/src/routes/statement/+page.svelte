<script lang="ts">
	import {
		AlertCircle,
		ArrowDownLeft,
		ArrowUpRight,
		ChevronLeft,
		ChevronRight,
		FileText,
		RefreshCw,
		Search,
		Sparkles,
		X
	} from 'lucide-svelte';
	import { ApiError, getStatement } from '$lib/api/client';
	import { Button, Card } from '$lib/components/ui';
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

	// Filter & pagination state
	let selectedType = $state<string>('');
	let startDate = $state<string>('');
	let endDate = $state<string>('');
	let searchQuery = $state<string>('');
	let currentPage = $state<number>(1);

	// Data state
	let loading = $state<boolean>(false);
	let error = $state<string | null>(null);
	let result = $state<PagedResult<StatementReadModel> | null>(null);
	let activeFetchKey = $state<string>('');

	const hasServerFilters = $derived(Boolean(selectedType || startDate || endDate));
	const hasAnyFilter = $derived(Boolean(hasServerFilters || searchQuery.trim()));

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
			const type = normalizeText(formatTypeLabel(item.tipo));
			return desc.includes(q) || cat.includes(q) || type.includes(q);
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
				return 'Transf. recebida';
			case 'TransferenciaEnviada':
				return 'Transf. enviada';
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
			const data = await getStatement(accountId, {
				tipo: tipo || undefined,
				dataInicio: inicio ? `${inicio}T00:00:00Z` : undefined,
				dataFim: fim ? `${fim}T23:59:59Z` : undefined,
				pagina: page,
				tamanhoPagina: PAGE_SIZE
			});
			result = data;
		} catch (err) {
			if (err instanceof ApiError) {
				error = err.message;
			} else {
				error = 'Não foi possível carregar o extrato. Tente novamente.';
			}
		} finally {
			loading = false;
		}
	}

	function reloadCurrentStatement(): void {
		if (!accountStore.accountId) return;
		fetchStatement(accountStore.accountId, selectedType, startDate, endDate, currentPage, true);
	}

	$effect(() => {
		const accountId = accountStore.accountId;
		const tipo = selectedType;
		const inicio = startDate;
		const fim = endDate;
		const page = currentPage;

		if (!accountId) {
			result = null;
			activeFetchKey = '';
			return;
		}

		fetchStatement(accountId, tipo, inicio, fim, page);
	});

	function selectType(value: string): void {
		selectedType = value;
		currentPage = 1;
	}

	function handleStartDateChange(event: Event): void {
		const target = event.currentTarget as HTMLInputElement;
		startDate = target.value;
		currentPage = 1;
	}

	function handleEndDateChange(event: Event): void {
		const target = event.currentTarget as HTMLInputElement;
		endDate = target.value;
		currentPage = 1;
	}

	function clearFilters(): void {
		selectedType = '';
		startDate = '';
		endDate = '';
		searchQuery = '';
		currentPage = 1;
	}

	function goToPage(page: number): void {
		if (page < 1 || page > totalPages) return;
		currentPage = page;
	}
</script>

<svelte:head>
	<title>Extrato Inteligente — InovaBank PJ</title>
</svelte:head>

{#if !accountStore.accountId}
	<Card class="mx-auto max-w-lg py-10 text-center">
		<div
			class="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-[var(--surface-muted)] text-[var(--text-muted)]"
		>
			<FileText class="h-6 w-6" />
		</div>
		<h1 class="mt-4 text-xl font-semibold text-[var(--text)]">Nenhuma conta conectada</h1>
		<p class="mt-2 text-sm text-[var(--text-muted)]">
			Conecte uma conta existente ou abra sua conta PJ para consultar o extrato inteligente.
		</p>
		<div class="mt-6 flex flex-wrap items-center justify-center gap-3">
			<a
				href="/"
				class="inline-flex h-10 items-center justify-center rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface)] px-4 text-sm font-medium text-[var(--text)] transition-colors hover:bg-[var(--surface-muted)]"
			>
				Conectar conta
			</a>
			<a
				href="/onboarding"
				class="inline-flex h-10 items-center justify-center rounded-[var(--radius-sm)] bg-[var(--brand)] px-4 text-sm font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
			>
				Abrir conta PJ
			</a>
		</div>
	</Card>
{:else}
	<div class="flex flex-col gap-5">
		<!-- Header -->
		<div class="flex flex-wrap items-center justify-between gap-3">
			<div>
				<div class="flex items-center gap-2">
					<h1 class="text-2xl font-bold tracking-tight text-[var(--text)]">Extrato Inteligente</h1>
					<span
						class="inline-flex items-center gap-1 rounded-full bg-[var(--brand-soft)] px-2.5 py-0.5 text-[11px] font-semibold text-[var(--brand-text)]"
					>
						<Sparkles class="h-3 w-3" />
						IA
					</span>
				</div>
				<p class="text-sm text-[var(--text-muted)]">
					Todas as suas movimentações organizadas por categoria automaticamente.
				</p>
			</div>

			<div class="flex items-center gap-2">
				<Button
					variant="secondary"
					size="sm"
					loading={loading}
					onclick={reloadCurrentStatement}
				>
					<RefreshCw class="h-3.5 w-3.5" />
					Atualizar
				</Button>
				<a
					href="/transactions"
					class="inline-flex h-8 items-center justify-center rounded-[var(--radius-sm)] bg-[var(--brand)] px-3 text-xs font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
				>
					Nova movimentação
				</a>
			</div>
		</div>

		<!-- Filter Bar -->
		<Card class="space-y-4">
			<div class="flex flex-wrap items-center justify-between gap-3">
				<!-- Type chips -->
				<div class="flex flex-wrap items-center gap-1.5" role="group" aria-label="Filtrar por tipo">
					{#each typeChips as chip}
						{@const active = selectedType === chip.value}
						<button
							type="button"
							onclick={() => selectType(chip.value)}
							aria-pressed={active}
							class="h-8 rounded-full px-3.5 text-xs font-medium transition-colors cursor-pointer {active
								? 'bg-[#111827] text-white dark:bg-[var(--brand)] dark:text-[#111827]'
								: 'border border-[var(--border)] bg-[var(--surface)] text-[var(--text-muted)] hover:bg-[var(--surface-muted)] hover:text-[var(--text)]'}"
						>
							{chip.label}
						</button>
					{/each}
				</div>

				{#if hasAnyFilter}
					<button
						type="button"
						onclick={clearFilters}
						class="inline-flex items-center gap-1 text-xs font-medium text-[var(--text-muted)] transition-colors hover:text-[var(--text)] cursor-pointer"
					>
						<X class="h-3.5 w-3.5" />
						Limpar filtros
					</button>
				{/if}
			</div>

			<div class="grid gap-3 md:grid-cols-12">
				<!-- Instant client-side search -->
				<div class="relative md:col-span-6">
					<Search
						class="pointer-events-none absolute top-1/2 left-3 h-4 w-4 -translate-y-1/2 text-[var(--text-muted)]"
						aria-hidden="true"
					/>
					<input
						type="search"
						bind:value={searchQuery}
						placeholder="Buscar por descrição ou categoria..."
						aria-label="Buscar por descrição ou categoria"
						class="h-10 w-full rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface)] pr-3 pl-9 text-sm text-[var(--text)] placeholder:text-[var(--text-muted)]/70 focus:border-[var(--brand-text)] focus:outline-none focus:ring-2 focus:ring-[var(--brand)]/40"
					/>
				</div>

				<!-- Start Date -->
				<div class="flex items-center gap-2 md:col-span-3">
					<label for="statement-start" class="sr-only">Data inicial</label>
					<input
						id="statement-start"
						type="date"
						value={startDate}
						onchange={handleStartDateChange}
						title="Data inicial"
						class="h-10 w-full rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 text-sm text-[var(--text)] focus:border-[var(--brand-text)] focus:outline-none focus:ring-2 focus:ring-[var(--brand)]/40"
					/>
				</div>

				<!-- End Date -->
				<div class="flex items-center gap-2 md:col-span-3">
					<label for="statement-end" class="sr-only">Data final</label>
					<input
						id="statement-end"
						type="date"
						value={endDate}
						onchange={handleEndDateChange}
						title="Data final"
						class="h-10 w-full rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 text-sm text-[var(--text)] focus:border-[var(--brand-text)] focus:outline-none focus:ring-2 focus:ring-[var(--brand)]/40"
					/>
				</div>
			</div>
		</Card>

		<!-- Error feedback -->
		{#if error}
			<div
				class="flex flex-wrap items-center justify-between gap-3 rounded-[var(--radius-md)] border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]"
				role="alert"
			>
				<div class="flex items-center gap-2">
					<AlertCircle class="h-4 w-4 shrink-0" />
					<span>{error}</span>
				</div>
				<Button variant="secondary" size="sm" onclick={reloadCurrentStatement}>
					Tentar novamente
				</Button>
			</div>
		{/if}

		<!-- Results Card -->
		<Card padded={false} class="overflow-hidden">
			{#if loading && !result}
				<div class="divide-y divide-[var(--border)] px-5 sm:px-6">
					{#each [1, 2, 3, 4, 5, 6] as _}
						<div class="flex items-center justify-between gap-4 py-4">
							<div class="flex items-center gap-3">
								<div class="h-4 w-24 animate-pulse rounded bg-[var(--surface-muted)]"></div>
								<div class="h-4 w-48 animate-pulse rounded bg-[var(--surface-muted)]"></div>
							</div>
							<div class="h-5 w-20 animate-pulse rounded-full bg-[var(--surface-muted)]"></div>
							<div class="h-4 w-24 animate-pulse rounded bg-[var(--surface-muted)]"></div>
						</div>
					{/each}
				</div>
			{:else if filteredItems.length === 0}
				<div class="flex flex-col items-center justify-center px-6 py-14 text-center">
					<div
						class="flex h-12 w-12 items-center justify-center rounded-full bg-[var(--surface-muted)] text-[var(--text-muted)]"
					>
						<FileText class="h-5 w-5" />
					</div>
					<h2 class="mt-4 text-base font-semibold text-[var(--text)]">
						{#if hasAnyFilter}
							Nenhuma movimentação encontrada
						{:else}
							Seu extrato ainda está vazio
						{/if}
					</h2>
					<p class="mt-1 max-w-sm text-sm text-[var(--text-muted)]">
						{#if hasAnyFilter}
							Tente ajustar a busca ou os filtros selecionados para ver outros lançamentos.
						{:else}
							Realize um depósito, saque ou transferência para começar a acompanhar suas
							movimentações aqui.
						{/if}
					</p>
					<div class="mt-5 flex flex-wrap items-center justify-center gap-2.5">
						{#if hasAnyFilter}
							<Button variant="secondary" size="sm" onclick={clearFilters}>
								Limpar filtros
							</Button>
						{/if}
						<a
							href="/transactions"
							class="inline-flex h-9 items-center justify-center rounded-[var(--radius-sm)] bg-[var(--brand)] px-4 text-xs font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)]"
						>
							Fazer movimentação
						</a>
					</div>
				</div>
			{:else}
				<!-- Desktop Table -->
				<div class="hidden overflow-x-auto md:block">
					<table class="w-full text-left text-sm">
						<thead>
							<tr
								class="border-b border-[var(--border)] bg-[var(--surface-muted)]/60 text-xs font-semibold tracking-wide text-[var(--text-muted)] uppercase"
							>
								<th class="px-6 py-3.5">Data</th>
								<th class="px-6 py-3.5">Descrição</th>
								<th class="px-6 py-3.5">Categoria</th>
								<th class="px-6 py-3.5">Tipo</th>
								<th class="px-6 py-3.5 text-right">Valor</th>
							</tr>
						</thead>
						<tbody class="divide-y divide-[var(--border)]">
							{#each filteredItems as item (item.id)}
								{@const credit = isCredit(item.tipo)}
								<tr class="transition-colors hover:bg-[var(--surface-muted)]/40">
									<td class="whitespace-nowrap px-6 py-4 text-xs text-[var(--text-muted)] tabular-nums">
										{formatDateTime(item.data)}
									</td>
									<td class="px-6 py-4">
										<div class="flex items-center gap-2.5">
											<span
												class="flex h-7 w-7 shrink-0 items-center justify-center rounded-full {credit
													? 'bg-[var(--brand-soft)] text-[var(--brand-text)]'
													: 'bg-[var(--surface-muted)] text-[var(--text-muted)]'}"
												aria-hidden="true"
											>
												{#if credit}
													<ArrowDownLeft class="h-3.5 w-3.5" />
												{:else}
													<ArrowUpRight class="h-3.5 w-3.5" />
												{/if}
											</span>
											<span class="font-medium text-[var(--text)]">
												{item.descricao || formatTypeLabel(item.tipo)}
											</span>
										</div>
									</td>
									<td class="whitespace-nowrap px-6 py-4">
										<span
											class="inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-medium {categoryBadgeClasses(
												item.category || 'Outros'
											)}"
										>
											{item.category || 'Outros'}
										</span>
									</td>
									<td class="whitespace-nowrap px-6 py-4 text-xs text-[var(--text-muted)]">
										{formatTypeLabel(item.tipo)}
									</td>
									<td
										class="whitespace-nowrap px-6 py-4 text-right font-semibold tabular-nums {credit
											? 'text-[var(--success)]'
											: 'text-[var(--text)]'}"
									>
										{#if accountStore.hideBalance}
											R$ ••••
										{:else}
											{credit ? '+' : '-'} {formatCurrency(Math.abs(item.valor))}
										{/if}
									</td>
								</tr>
							{/each}
						</tbody>
					</table>
				</div>

				<!-- Mobile Card List -->
				<ul class="divide-y divide-[var(--border)] md:hidden">
					{#each filteredItems as item (item.id)}
						{@const credit = isCredit(item.tipo)}
						<li class="flex items-start justify-between gap-3 px-4 py-4">
							<div class="flex min-w-0 items-start gap-3">
								<span
									class="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-full {credit
										? 'bg-[var(--brand-soft)] text-[var(--brand-text)]'
										: 'bg-[var(--surface-muted)] text-[var(--text-muted)]'}"
									aria-hidden="true"
								>
									{#if credit}
										<ArrowDownLeft class="h-4 w-4" />
									{:else}
										<ArrowUpRight class="h-4 w-4" />
									{/if}
								</span>

								<div class="min-w-0">
									<p class="truncate text-sm font-medium text-[var(--text)]">
										{item.descricao || formatTypeLabel(item.tipo)}
									</p>
									<p class="mt-0.5 text-xs text-[var(--text-muted)]">
										{formatTypeLabel(item.tipo)} · {formatDateTime(item.data)}
									</p>
									<span
										class="mt-1.5 inline-flex items-center rounded-full border px-2 py-0.5 text-[11px] font-medium {categoryBadgeClasses(
											item.category || 'Outros'
										)}"
									>
										{item.category || 'Outros'}
									</span>
								</div>
							</div>

							<p
								class="shrink-0 text-sm font-semibold tabular-nums {credit
									? 'text-[var(--success)]'
									: 'text-[var(--text)]'}"
							>
								{#if accountStore.hideBalance}
									R$ ••••
								{:else}
									{credit ? '+' : '-'} {formatCurrency(Math.abs(item.valor))}
								{/if}
							</p>
						</li>
					{/each}
				</ul>
			{/if}

			<!-- Pagination Footer -->
			{#if result && totalRecords > 0}
				<div
					class="flex flex-wrap items-center justify-between gap-3 border-t border-[var(--border)] bg-[var(--surface)] px-5 py-3.5 sm:px-6"
				>
					<p class="text-xs text-[var(--text-muted)]">
						Página <span class="font-semibold text-[var(--text)]">{currentPage}</span> de
						<span class="font-semibold text-[var(--text)]">{totalPages}</span>
						· {totalRecords}
						{totalRecords === 1 ? 'registro' : 'registros'}
						{#if searchQuery.trim()}
							<span class="ml-1">
								({filteredItems.length} nesta página)
							</span>
						{/if}
					</p>

					<div class="flex items-center gap-2">
						<Button
							variant="secondary"
							size="sm"
							disabled={!canPrev || loading}
							onclick={() => goToPage(currentPage - 1)}
						>
							<ChevronLeft class="h-4 w-4" />
							Anterior
						</Button>
						<Button
							variant="secondary"
							size="sm"
							disabled={!canNext || loading}
							onclick={() => goToPage(currentPage + 1)}
						>
							Próxima
							<ChevronRight class="h-4 w-4" />
						</Button>
					</div>
				</div>
			{/if}
		</Card>
	</div>
{/if}
