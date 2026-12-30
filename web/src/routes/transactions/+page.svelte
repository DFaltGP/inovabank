<script lang="ts">
	import { page } from '$app/state';
	import Icon from '@iconify/svelte';
	import { apiClient, ApiError } from '$lib/api/client';
	import { Button, Card, EmptyState, Input, ProgressSteps, type StepItem } from '$lib/components/ui';
	import { accountStore } from '$lib/state/account.svelte';
	import { normalizeAccountStatus } from '$lib/types/api';

	type OperationType = 'transfer' | 'deposit' | 'withdraw';

	interface OperationMeta {
		id: OperationType;
		label: string;
		actionLabel: string;
		summaryLabel: string;
		descriptionMax: number;
		descriptionPlaceholder: string;
		confirmLabel: string;
	}

	const OPERATIONS: Record<OperationType, OperationMeta> = {
		transfer: {
			id: 'transfer',
			label: 'Transferir',
			actionLabel: 'Transferência',
			summaryLabel: 'Transferência',
			descriptionMax: 83,
			descriptionPlaceholder: 'Ex.: Pagamento fornecedor',
			confirmLabel: 'Confirmar transferência'
		},
		deposit: {
			id: 'deposit',
			label: 'Depositar',
			actionLabel: 'Depósito',
			summaryLabel: 'Depósito',
			descriptionMax: 100,
			descriptionPlaceholder: 'Ex.: Aporte inicial',
			confirmLabel: 'Confirmar depósito'
		},
		withdraw: {
			id: 'withdraw',
			label: 'Sacar',
			actionLabel: 'Saque',
			summaryLabel: 'Saque',
			descriptionMax: 100,
			descriptionPlaceholder: 'Ex.: Retirada de caixa',
			confirmLabel: 'Confirmar saque'
		}
	};

	const TAB_ORDER: OperationType[] = ['transfer', 'deposit', 'withdraw'];

	const STEPS: StepItem[] = [
		{ label: 'Dados' },
		{ label: 'Revisão' }
	];

	function parseOperationFromQuery(raw: string | null): OperationType {
		if (raw === 'deposit' || raw === 'withdraw' || raw === 'transfer') return raw;
		return 'transfer';
	}

	let operation = $state<OperationType>(parseOperationFromQuery(page.url.searchParams.get('type')));
	let step = $state<0 | 1>(0);
	let amountInput = $state('');
	let destinationId = $state('');
	let description = $state('');
	let protocolId = $state('');

	let fieldErrors = $state<{ amount?: string; destination?: string; description?: string }>({});
	let submitError = $state<string | null>(null);
	let submitting = $state(false);
	let lastLoadedAccountId = $state<string | null>(null);

	let completedOperation = $state<{
		type: OperationType;
		amount: number;
		destinationId?: string;
		description: string;
		protocolId: string;
		newBalance: number | null;
	} | null>(null);

	$effect(() => {
		const queryType = page.url.searchParams.get('type');
		if (queryType === 'deposit' || queryType === 'withdraw' || queryType === 'transfer') {
			if (queryType !== operation && !completedOperation && step === 0) {
				operation = queryType;
				fieldErrors = {};
				submitError = null;
			}
		}
	});

	$effect(() => {
		const id = accountStore.accountId;
		if (!id) {
			lastLoadedAccountId = null;
			return;
		}
		if (id === lastLoadedAccountId) return;
		lastLoadedAccountId = id;
		void loadActiveAccount(id);
	});

	async function loadActiveAccount(id: string): Promise<void> {
		const [acct, bal] = await Promise.allSettled([
			apiClient.getAccountById(id),
			apiClient.getBalance(id)
		]);
		if (acct.status === 'fulfilled') accountStore.setAccount(acct.value);
		if (bal.status === 'fulfilled') accountStore.setBalance(bal.value);
	}

	async function waitForUpdatedBalance(
		id: string,
		previousBalance: number | null
	): Promise<number | null> {
		let latest = previousBalance;
		for (let attempt = 0; attempt < 8; attempt++) {
			if (attempt > 0) {
				await new Promise((resolve) => setTimeout(resolve, 500));
			}
			try {
				const freshBalance = await apiClient.getBalance(id);
				accountStore.setBalance(freshBalance);
				latest = freshBalance.saldo;
				if (previousBalance === null || freshBalance.saldo !== previousBalance) {
					return latest;
				}
			} catch {
				// Silencioso — tenta novamente enquanto o read model sincroniza
			}
		}
		return latest;
	}

	const currentMeta = $derived(OPERATIONS[operation]);
	const accountStatus = $derived(
		accountStore.account ? normalizeAccountStatus(accountStore.account.status) : null
	);
	const isAccountInactive = $derived(accountStatus === 'Bloqueada' || accountStatus === 'Encerrada');
	const availableBalance = $derived(
		accountStore.balance?.saldo ?? accountStore.account?.balance ?? null
	);
	const shortProtocol = $derived(
		protocolId.length > 14 ? `${protocolId.slice(0, 8)}…${protocolId.slice(-4)}` : protocolId
	);

	function formatBRL(value: number): string {
		return new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(value);
	}

	function parseBRLAmount(raw: string): number {
		const cleaned = raw.replace(/\s+/g, '').replace(/R\$/gi, '').trim();
		if (!cleaned) return Number.NaN;
		let normalized = cleaned;
		if (cleaned.includes(',') && cleaned.includes('.')) {
			normalized =
				cleaned.lastIndexOf(',') > cleaned.lastIndexOf('.')
					? cleaned.replace(/\./g, '').replace(',', '.')
					: cleaned.replace(/,/g, '');
		} else if (cleaned.includes(',')) {
			normalized = cleaned.replace(',', '.');
		}
		const parsed = Number(normalized);
		return Number.isFinite(parsed) ? parsed : Number.NaN;
	}

	const parsedAmount = $derived(parseBRLAmount(amountInput));

	function selectOperation(next: OperationType): void {
		if (next === operation && !completedOperation) return;
		operation = next;
		step = 0;
		fieldErrors = {};
		submitError = null;
		completedOperation = null;
		protocolId = '';
		if (description.length > OPERATIONS[next].descriptionMax) {
			description = description.slice(0, OPERATIONS[next].descriptionMax);
		}
	}

	function validateStepOne(): boolean {
		const errors: { amount?: string; destination?: string; description?: string } = {};
		const amount = parseBRLAmount(amountInput);

		if (Number.isNaN(amount) || amount <= 0) {
			errors.amount = 'Informe um valor maior que zero.';
		} else if (
			(operation === 'withdraw' || operation === 'transfer') &&
			availableBalance !== null &&
			amount > availableBalance
		) {
			errors.amount = `Saldo insuficiente (${formatBRL(availableBalance)}).`;
		}

		if (operation === 'transfer') {
			const dest = destinationId.trim();
			if (!dest) {
				errors.destination = 'Informe a conta de destino.';
			} else if (accountStore.accountId && dest === accountStore.accountId) {
				errors.destination = 'A conta de destino deve ser diferente da origem.';
			}
		}

		if (!description.trim()) {
			errors.description = 'Informe uma descrição.';
		} else if (description.length > currentMeta.descriptionMax) {
			errors.description = `Máximo de ${currentMeta.descriptionMax} caracteres.`;
		}

		fieldErrors = errors;
		return Object.keys(errors).length === 0;
	}

	function handleContinue(): void {
		submitError = null;
		if (!validateStepOne()) return;
		if (!protocolId) protocolId = crypto.randomUUID();
		step = 1;
	}

	async function handleConfirm(): Promise<void> {
		const activeId = accountStore.accountId;
		if (!activeId) return;

		const amount = parseBRLAmount(amountInput);
		const keyToUse = protocolId || crypto.randomUUID();
		protocolId = keyToUse;
		const trimmedDesc = description.trim();
		const trimmedDest = destinationId.trim();

		submitting = true;
		submitError = null;
		try {
			if (operation === 'transfer') {
				await apiClient.transfer(activeId, {
					contaDestinoId: trimmedDest,
					valor: amount,
					moeda: 'BRL',
					descricao: trimmedDesc,
					idempotencyKey: keyToUse
				});
			} else if (operation === 'deposit') {
				await apiClient.deposit(activeId, {
					valor: amount,
					moeda: 'BRL',
					descricao: trimmedDesc,
					idempotencyKey: keyToUse
				});
			} else {
				await apiClient.withdraw(activeId, {
					valor: amount,
					moeda: 'BRL',
					descricao: trimmedDesc,
					idempotencyKey: keyToUse
				});
			}

			const updatedBalance = await waitForUpdatedBalance(activeId, availableBalance);

			completedOperation = {
				type: operation,
				amount,
				destinationId: operation === 'transfer' ? trimmedDest : undefined,
				description: trimmedDesc,
				protocolId: keyToUse,
				newBalance: updatedBalance
			};
		} catch (err) {
			submitError =
				err instanceof ApiError ? err.message : 'Não foi possível concluir a operação.';
		} finally {
			submitting = false;
		}
	}

	function handleNewOperation(): void {
		amountInput = '';
		destinationId = '';
		description = '';
		protocolId = '';
		fieldErrors = {};
		submitError = null;
		completedOperation = null;
		step = 0;
	}
</script>

<svelte:head>
	<title>Movimentações — InovaBank</title>
</svelte:head>

<div class="mx-auto flex w-full max-w-xl flex-col gap-6">
	{#if !accountStore.accountId}
		<EmptyState
			imageSrc="/images/empty-account.jpg"
			imageAlt="Nenhuma conta conectada"
			title="Nenhuma conta conectada"
			description="Conecte uma conta existente ou abra uma nova para movimentar seu saldo."
		>
			{#snippet actions()}
				<a
					href="/"
					class="inline-flex h-10 items-center justify-center rounded-lg border border-[var(--border)] bg-[var(--surface)] px-5 text-sm font-medium text-[var(--text)] shadow-sm transition-colors hover:bg-[var(--surface-muted)]"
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
		<!-- Tabs -->
		<div
			role="tablist"
			aria-label="Tipo de operação"
			class="grid grid-cols-3 gap-1 rounded-xl border border-[var(--border)] bg-[var(--surface-muted)] p-1"
		>
			{#each TAB_ORDER as tab}
				<button
					type="button"
					role="tab"
					aria-selected={operation === tab}
					onclick={() => selectOperation(tab)}
					class="h-9 rounded-lg text-sm font-medium transition-colors cursor-pointer {operation === tab
						? 'bg-[var(--surface)] text-[var(--text)]'
						: 'text-[var(--text-muted)] hover:text-[var(--text)]'}"
				>
					{OPERATIONS[tab].label}
				</button>
			{/each}
		</div>

		<!-- Saldo compacto -->
		<div class="flex items-center justify-between text-sm">
			<span class="text-[var(--text-muted)]">Saldo disponível</span>
			<span class="font-semibold tabular-nums text-[var(--text)]">
				{#if accountStore.hideBalance}
					R$ ••••••
				{:else if availableBalance !== null}
					{formatBRL(availableBalance)}
				{:else}
					—
				{/if}
			</span>
		</div>

		{#if isAccountInactive}
			<p
				role="alert"
				class="rounded-lg border border-[var(--warning)]/30 bg-[var(--warning-soft)] px-4 py-3 text-sm text-[var(--warning)]"
			>
				Conta {accountStatus?.toLowerCase()}. Reative em
				<a href="/settings" class="font-medium underline">Configurações</a>.
			</p>
		{/if}

		{#if completedOperation}
			<Card class="flex flex-col gap-5 p-7">
				<div class="flex flex-col items-center gap-2 text-center">
					<Icon icon="solar:check-circle-linear" class="h-11 w-11 text-[var(--brand-text)]" />
					<h2 class="text-lg font-semibold text-[var(--text)]">
						{OPERATIONS[completedOperation.type].summaryLabel} concluída
					</h2>
				</div>

				<dl class="divide-y divide-[var(--border)] rounded-xl border border-[var(--border)] text-sm">
					<div class="flex justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">Valor</dt>
						<dd class="font-semibold tabular-nums text-[var(--text)]">
							{formatBRL(completedOperation.amount)}
						</dd>
					</div>
					{#if completedOperation.destinationId}
						<div class="flex justify-between gap-4 px-4 py-3">
							<dt class="text-[var(--text-muted)]">Destino</dt>
							<dd class="truncate font-mono text-xs text-[var(--text)]">
								{completedOperation.destinationId}
							</dd>
						</div>
					{/if}
					<div class="flex justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">Descrição</dt>
						<dd class="text-right text-[var(--text)]">{completedOperation.description}</dd>
					</div>
					<div class="flex justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">Protocolo</dt>
						<dd class="font-mono text-xs text-[var(--text-muted)]" title={completedOperation.protocolId}>
							{completedOperation.protocolId.slice(0, 8)}…{completedOperation.protocolId.slice(-4)}
						</dd>
					</div>
				</dl>

				<div class="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
					<a
						href="/statement"
						class="inline-flex h-10 items-center justify-center rounded-lg border border-[var(--border)] px-4 text-sm font-medium text-[var(--text)] hover:bg-[var(--surface-muted)]"
					>
						Ver extrato
					</a>
					<Button variant="primary" onclick={handleNewOperation}>Nova operação</Button>
				</div>
			</Card>
		{:else}
			<Card class="flex flex-col gap-6 p-7">
				<ProgressSteps steps={STEPS} currentStep={step} />

				{#if step === 0}
					<form
						class="flex flex-col gap-5"
						onsubmit={(e) => {
							e.preventDefault();
							handleContinue();
						}}
						novalidate
					>
						<Input
							id="tx-amount"
							label="Valor (R$)"
							type="text"
							inputmode="decimal"
							placeholder="0,00"
							bind:value={amountInput}
							error={fieldErrors.amount}
							oninput={() => {
								if (fieldErrors.amount) fieldErrors = { ...fieldErrors, amount: undefined };
								protocolId = '';
							}}
						/>

						{#if operation === 'transfer'}
							<Input
								id="tx-destination"
								label="Conta de destino"
								type="text"
								placeholder="Cole o código da conta"
								bind:value={destinationId}
								error={fieldErrors.destination}
								oninput={() => {
									if (fieldErrors.destination) fieldErrors = { ...fieldErrors, destination: undefined };
									protocolId = '';
								}}
							/>
						{/if}

						<div class="flex flex-col gap-1.5">
							<div class="flex items-center justify-between">
								<label for="tx-description" class="text-sm font-medium text-[var(--text)]">
									Descrição
								</label>
								<span class="text-xs tabular-nums text-[var(--text-muted)]">
									{description.length}/{currentMeta.descriptionMax}
								</span>
							</div>
							<input
								id="tx-description"
								type="text"
								maxlength={currentMeta.descriptionMax}
								placeholder={currentMeta.descriptionPlaceholder}
								bind:value={description}
								oninput={() => {
									if (fieldErrors.description) fieldErrors = { ...fieldErrors, description: undefined };
									protocolId = '';
								}}
								class="h-10 w-full rounded-lg border bg-[var(--surface)] px-3 text-sm text-[var(--text)] placeholder:text-[var(--text-muted)]/70 focus:outline-none {fieldErrors.description
									? 'border-[var(--danger)]'
									: 'border-[var(--border)] focus:border-[var(--text)]'}"
							/>
							{#if fieldErrors.description}
								<p class="text-xs text-[var(--danger)]" role="alert">{fieldErrors.description}</p>
							{/if}
						</div>

						<div class="flex justify-end pt-2">
							<Button type="submit" variant="primary" size="lg">
								Continuar
								<Icon icon="solar:arrow-right-linear" class="h-4 w-4" />
							</Button>
						</div>
					</form>
				{:else}
					<div class="flex flex-col gap-5">
						<h2 class="text-base font-semibold text-[var(--text)]">Confira os dados</h2>

						<dl class="divide-y divide-[var(--border)] rounded-xl border border-[var(--border)] text-sm">
							<div class="flex justify-between gap-4 px-4 py-3">
								<dt class="text-[var(--text-muted)]">Operação</dt>
								<dd class="font-medium text-[var(--text)]">{currentMeta.actionLabel}</dd>
							</div>
							<div class="flex justify-between gap-4 px-4 py-3">
								<dt class="text-[var(--text-muted)]">Valor</dt>
								<dd class="font-semibold tabular-nums text-[var(--text)]">
									{Number.isFinite(parsedAmount) ? formatBRL(parsedAmount) : '—'}
								</dd>
							</div>
							{#if operation === 'transfer'}
								<div class="flex justify-between gap-4 px-4 py-3">
									<dt class="text-[var(--text-muted)]">Destino</dt>
									<dd class="break-all text-right font-mono text-xs text-[var(--text)]">
										{destinationId.trim()}
									</dd>
								</div>
							{/if}
							<div class="flex justify-between gap-4 px-4 py-3">
								<dt class="text-[var(--text-muted)]">Descrição</dt>
								<dd class="text-right text-[var(--text)]">{description.trim()}</dd>
							</div>
							<div class="flex justify-between gap-4 px-4 py-3">
								<dt class="text-[var(--text-muted)]">Protocolo</dt>
								<dd class="font-mono text-xs text-[var(--text-muted)]" title={protocolId}>
									{shortProtocol}
								</dd>
							</div>
						</dl>

						{#if submitError}
							<p
								role="alert"
								class="rounded-lg border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]"
							>
								{submitError}
							</p>
						{/if}

						<div class="flex flex-col-reverse gap-3 sm:flex-row sm:justify-between">
							<Button variant="secondary" disabled={submitting} onclick={() => (step = 0)}>
								Editar
							</Button>
							<Button variant="primary" size="lg" loading={submitting} onclick={handleConfirm}>
								{submitting ? 'Processando...' : currentMeta.confirmLabel}
							</Button>
						</div>
					</div>
				{/if}
			</Card>
		{/if}
	{/if}
</div>
