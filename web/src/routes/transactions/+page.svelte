<script lang="ts">
	import { page } from '$app/state';
	import {
		AlertCircle,
		ArrowDownLeft,
		ArrowLeft,
		ArrowLeftRight,
		ArrowUpRight,
		Building2,
		CheckCircle2,
		FileText,
		PlusCircle,
		ShieldCheck
	} from 'lucide-svelte';
	import { apiClient, ApiError } from '$lib/api/client';
	import { Badge, Button, Card, Input, ProgressSteps, type StepItem } from '$lib/components/ui';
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
			actionLabel: 'Transferência entre contas',
			summaryLabel: 'Transferência',
			descriptionMax: 83,
			descriptionPlaceholder: 'Ex.: Pagamento de fornecedor NF 1042',
			confirmLabel: 'Confirmar transferência'
		},
		deposit: {
			id: 'deposit',
			label: 'Depositar',
			actionLabel: 'Depósito em conta',
			summaryLabel: 'Depósito',
			descriptionMax: 100,
			descriptionPlaceholder: 'Ex.: Aporte de capital de giro',
			confirmLabel: 'Confirmar depósito'
		},
		withdraw: {
			id: 'withdraw',
			label: 'Sacar',
			actionLabel: 'Saque da conta',
			summaryLabel: 'Saque',
			descriptionMax: 100,
			descriptionPlaceholder: 'Ex.: Retirada para caixa operacional',
			confirmLabel: 'Confirmar saque'
		}
	};

	const TAB_ORDER: OperationType[] = ['transfer', 'deposit', 'withdraw'];

	const STEPS: StepItem[] = [
		{ label: 'Dados', description: 'Informe os detalhes da operação' },
		{ label: 'Revisão', description: 'Confira antes de confirmar' }
	];

	function parseOperationFromQuery(raw: string | null): OperationType {
		if (raw === 'deposit' || raw === 'withdraw' || raw === 'transfer') {
			return raw;
		}
		return 'transfer';
	}

	let operation = $state<OperationType>(parseOperationFromQuery(page.url.searchParams.get('type')));
	let step = $state<0 | 1>(0);
	let amountInput = $state('');
	let destinationId = $state('');
	let description = $state('');
	let idempotencyKey = $state('');

	let fieldErrors = $state<{ amount?: string; destination?: string; description?: string }>({});
	let submitError = $state<string | null>(null);
	let submitting = $state(false);
	let loadingAccount = $state(false);

	let completedOperation = $state<{
		type: OperationType;
		amount: number;
		destinationId?: string;
		description: string;
		idempotencyKey: string;
		newBalance: number | null;
	} | null>(null);

	let lastLoadedAccountId = $state<string | null>(null);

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
		loadingAccount = true;
		try {
			const [acct, bal] = await Promise.allSettled([
				apiClient.getAccountById(id),
				apiClient.getBalance(id)
			]);
			if (acct.status === 'fulfilled') {
				accountStore.setAccount(acct.value);
			}
			if (bal.status === 'fulfilled') {
				accountStore.setBalance(bal.value);
			}
		} finally {
			loadingAccount = false;
		}
	}

	const currentMeta = $derived(OPERATIONS[operation]);
	const accountStatus = $derived(
		accountStore.account ? normalizeAccountStatus(accountStore.account.status) : null
	);
	const isAccountInactive = $derived(accountStatus === 'Bloqueada' || accountStatus === 'Encerrada');
	const availableBalance = $derived(
		accountStore.balance?.saldo ?? accountStore.account?.balance ?? null
	);
	const descriptionLength = $derived(description.length);
	const remainingChars = $derived(currentMeta.descriptionMax - descriptionLength);
	const shortIdempotencyKey = $derived(
		idempotencyKey.length > 16
			? `${idempotencyKey.slice(0, 8)}…${idempotencyKey.slice(-6)}`
			: idempotencyKey
	);

	function formatBRL(value: number): string {
		return new Intl.NumberFormat('pt-BR', {
			style: 'currency',
			currency: 'BRL'
		}).format(value);
	}

	function parseBRLAmount(raw: string): number {
		const cleaned = raw.replace(/\s+/g, '').replace(/R\$/gi, '').trim();
		if (!cleaned) return Number.NaN;

		// Handle Brazilian format (e.g., 1.250,50) and dot-decimal format (e.g., 1250.50)
		let normalized = cleaned;
		if (cleaned.includes(',') && cleaned.includes('.')) {
			if (cleaned.lastIndexOf(',') > cleaned.lastIndexOf('.')) {
				normalized = cleaned.replace(/\./g, '').replace(',', '.');
			} else {
				normalized = cleaned.replace(/,/g, '');
			}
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
		idempotencyKey = '';
		if (description.length > OPERATIONS[next].descriptionMax) {
			description = description.slice(0, OPERATIONS[next].descriptionMax);
		}
	}

	function validateStepOne(): boolean {
		const errors: { amount?: string; destination?: string; description?: string } = {};
		const amount = parseBRLAmount(amountInput);

		if (Number.isNaN(amount) || amount <= 0) {
			errors.amount = 'Informe um valor válido maior que R$ 0,00.';
		} else if (
			(operation === 'withdraw' || operation === 'transfer') &&
			availableBalance !== null &&
			amount > availableBalance
		) {
			errors.amount = `Saldo insuficiente. Disponível: ${formatBRL(availableBalance)}.`;
		}

		if (operation === 'transfer') {
			const trimmedDest = destinationId.trim();
			if (!trimmedDest) {
				errors.destination = 'Informe o ID da conta de destino.';
			} else if (accountStore.accountId && trimmedDest === accountStore.accountId) {
				errors.destination = 'A conta de destino deve ser diferente da conta de origem.';
			}
		}

		const trimmedDesc = description.trim();
		if (!trimmedDesc) {
			errors.description = 'Informe uma descrição para identificar esta movimentação.';
		} else if (description.length > currentMeta.descriptionMax) {
			errors.description = `A descrição deve ter no máximo ${currentMeta.descriptionMax} caracteres.`;
		}

		fieldErrors = errors;
		return Object.keys(errors).length === 0;
	}

	function handleContinue(): void {
		submitError = null;
		if (!validateStepOne()) return;

		if (!idempotencyKey) {
			idempotencyKey = crypto.randomUUID();
		}
		step = 1;
	}

	function handleBackToEdit(): void {
		submitError = null;
		step = 0;
	}

	async function handleConfirm(): Promise<void> {
		const activeId = accountStore.accountId;
		if (!activeId) return;

		const amount = parseBRLAmount(amountInput);
		if (Number.isNaN(amount) || amount <= 0) {
			step = 0;
			fieldErrors = { amount: 'Informe um valor válido maior que R$ 0,00.' };
			return;
		}

		const keyToUse = idempotencyKey || crypto.randomUUID();
		idempotencyKey = keyToUse;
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

			let updatedBalance: number | null = availableBalance;
			try {
				const freshBalance = await apiClient.getBalance(activeId);
				accountStore.setBalance(freshBalance);
				updatedBalance = freshBalance.saldo;
			} catch {
				// Mantém a confirmação visível mesmo se a atualização imediata do saldo falhar
			}

			completedOperation = {
				type: operation,
				amount,
				destinationId: operation === 'transfer' ? trimmedDest : undefined,
				description: trimmedDesc,
				idempotencyKey: keyToUse,
				newBalance: updatedBalance
			};
		} catch (err) {
			if (err instanceof ApiError) {
				submitError = err.message;
			} else if (err instanceof Error) {
				submitError = err.message;
			} else {
				submitError = 'Não foi possível concluir a operação. Tente novamente.';
			}
		} finally {
			submitting = false;
		}
	}

	function handleNewOperation(): void {
		amountInput = '';
		destinationId = '';
		description = '';
		idempotencyKey = '';
		fieldErrors = {};
		submitError = null;
		completedOperation = null;
		step = 0;
	}
</script>

<svelte:head>
	<title>Movimentações · InovaBank PJ</title>
</svelte:head>

<div class="mx-auto flex w-full max-w-2xl flex-col gap-6">
	<header class="flex flex-col gap-1">
		<h1 class="text-2xl font-semibold tracking-tight text-[var(--text)]">Movimentações</h1>
		<p class="text-sm text-[var(--text-muted)]">
			Faça transferências, depósitos ou saques em dois passos simples com revisão antes de confirmar.
		</p>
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
					Para realizar transferências, depósitos ou saques, conecte uma conta existente ou abra uma nova conta PJ.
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
		<!-- Tab switcher -->
		<div
			role="tablist"
			aria-label="Tipo de movimentação"
			class="grid grid-cols-3 gap-1 rounded-[var(--radius-md)] border border-[var(--border)] bg-[var(--surface-muted)] p-1"
		>
			{#each TAB_ORDER as tab}
				{@const meta = OPERATIONS[tab]}
				{@const active = operation === tab}
				<button
					type="button"
					role="tab"
					aria-selected={active}
					onclick={() => selectOperation(tab)}
					class="inline-flex h-10 items-center justify-center gap-2 rounded-[var(--radius-sm)] px-3 text-sm font-medium transition-colors cursor-pointer {active
						? 'bg-[var(--surface)] text-[var(--text)] shadow-[var(--shadow-card)]'
						: 'text-[var(--text-muted)] hover:text-[var(--text)]'}"
				>
					{#if tab === 'transfer'}
						<ArrowLeftRight class="h-4 w-4 {active ? 'text-[var(--brand-text)]' : ''}" />
					{:else if tab === 'deposit'}
						<ArrowDownLeft class="h-4 w-4 {active ? 'text-[var(--brand-text)]' : ''}" />
					{:else}
						<ArrowUpRight class="h-4 w-4 {active ? 'text-[var(--brand-text)]' : ''}" />
					{/if}
					<span>{meta.label}</span>
				</button>
			{/each}
		</div>

		<!-- Active account balance strip -->
		<div
			class="flex flex-wrap items-center justify-between gap-2 rounded-[var(--radius-md)] border border-[var(--border)] bg-[var(--surface)] px-4 py-3 text-sm"
		>
			<div class="flex items-center gap-2 text-[var(--text-muted)]">
				<span>Saldo disponível</span>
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
			<span class="font-semibold tabular-nums text-[var(--text)]">
				{#if loadingAccount && availableBalance === null}
					Carregando...
				{:else if accountStore.hideBalance}
					R$ ••••••
				{:else if availableBalance !== null}
					{formatBRL(availableBalance)}
				{:else}
					—
				{/if}
			</span>
		</div>

		{#if isAccountInactive}
			<div
				role="alert"
				class="flex items-start gap-2.5 rounded-[var(--radius-md)] border border-[var(--warning)]/30 bg-[var(--warning-soft)] px-4 py-3 text-sm text-[var(--warning)]"
			>
				<AlertCircle class="mt-0.5 h-4 w-4 shrink-0" />
				<p>
					Sua conta está com status <strong>{accountStatus}</strong>. Operações podem ser recusadas até que a conta volte a ficar ativa em
					<a href="/settings" class="underline font-medium">Configurações</a>.
				</p>
			</div>
		{/if}

		{#if completedOperation}
			{@const doneMeta = OPERATIONS[completedOperation.type]}
			<Card class="flex flex-col gap-5">
				<div class="flex flex-col items-center gap-2 text-center">
					<span
						class="flex h-12 w-12 items-center justify-center rounded-full bg-[var(--success-soft)] text-[var(--success)]"
					>
						<CheckCircle2 class="h-6 w-6" />
					</span>
					<h2 class="text-lg font-semibold text-[var(--text)]">
						{doneMeta.summaryLabel} realizada com sucesso
					</h2>
					<p class="text-sm text-[var(--text-muted)]">
						O saldo da sua conta já foi atualizado.
					</p>
				</div>

				<dl
					class="divide-y divide-[var(--border)] rounded-[var(--radius-md)] border border-[var(--border)] bg-[var(--surface-muted)]/50 text-sm"
				>
					<div class="flex items-center justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">Operação</dt>
						<dd class="font-medium text-[var(--text)]">{doneMeta.actionLabel}</dd>
					</div>
					<div class="flex items-center justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">Valor</dt>
						<dd class="font-semibold tabular-nums text-[var(--text)]">
							{formatBRL(completedOperation.amount)}
						</dd>
					</div>
					{#if completedOperation.destinationId}
						<div class="flex items-center justify-between gap-4 px-4 py-3">
							<dt class="text-[var(--text-muted)]">Conta de destino</dt>
							<dd class="truncate font-mono text-xs text-[var(--text)]">
								{completedOperation.destinationId}
							</dd>
						</div>
					{/if}
					<div class="flex items-center justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">Descrição</dt>
						<dd class="text-right text-[var(--text)]">{completedOperation.description}</dd>
					</div>
					<div class="flex items-center justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">Chave de idempotência</dt>
						<dd class="font-mono text-xs text-[var(--text-muted)]" title={completedOperation.idempotencyKey}>
							{completedOperation.idempotencyKey.slice(0, 8)}…{completedOperation.idempotencyKey.slice(-6)}
						</dd>
					</div>
					{#if completedOperation.newBalance !== null}
						<div class="flex items-center justify-between gap-4 px-4 py-3">
							<dt class="text-[var(--text-muted)]">Saldo atualizado</dt>
							<dd class="font-semibold tabular-nums text-[var(--brand-text)]">
								{accountStore.hideBalance ? 'R$ ••••••' : formatBRL(completedOperation.newBalance)}
							</dd>
						</div>
					{/if}
				</dl>

				<div class="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
					<a
						href="/statement"
						class="inline-flex h-10 items-center justify-center gap-2 rounded-[var(--radius-sm)] border border-[var(--border)] bg-[var(--surface)] px-4 text-sm font-medium text-[var(--text)] transition-colors hover:bg-[var(--surface-muted)]"
					>
						<FileText class="h-4 w-4" />
						Ver extrato
					</a>
					<Button variant="primary" onclick={handleNewOperation}>
						Nova operação
					</Button>
				</div>
			</Card>
		{:else}
			<Card class="flex flex-col gap-6">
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
							label="Valor (BRL)"
							type="text"
							inputmode="decimal"
							placeholder="0,00"
							bind:value={amountInput}
							error={fieldErrors.amount}
							helperText="Informe o valor em reais, maior que zero (ex.: 1.250,00)."
							oninput={() => {
								if (fieldErrors.amount) fieldErrors = { ...fieldErrors, amount: undefined };
								idempotencyKey = '';
							}}
						/>

						{#if operation === 'transfer'}
							<Input
								id="tx-destination"
								label="ID da conta de destino"
								type="text"
								placeholder="Cole o UUID da conta PJ de destino"
								bind:value={destinationId}
								error={fieldErrors.destination}
								helperText="Você encontra o ID da conta na tela de Configurações da empresa."
								oninput={() => {
									if (fieldErrors.destination) {
										fieldErrors = { ...fieldErrors, destination: undefined };
									}
									idempotencyKey = '';
								}}
							/>
						{/if}

						<div class="flex flex-col gap-1.5">
							<div class="flex items-center justify-between gap-2">
								<label for="tx-description" class="text-sm font-medium text-[var(--text)]">
									Descrição
								</label>
								<span
									class="text-xs tabular-nums {remainingChars < 10
										? 'font-medium text-[var(--warning)]'
										: 'text-[var(--text-muted)]'}"
								>
									{descriptionLength}/{currentMeta.descriptionMax}
								</span>
							</div>
							<input
								id="tx-description"
								type="text"
								maxlength={currentMeta.descriptionMax}
								placeholder={currentMeta.descriptionPlaceholder}
								bind:value={description}
								aria-invalid={fieldErrors.description ? 'true' : undefined}
								aria-describedby={fieldErrors.description ? 'tx-description-error' : 'tx-description-helper'}
								oninput={() => {
									if (fieldErrors.description) {
										fieldErrors = { ...fieldErrors, description: undefined };
									}
									idempotencyKey = '';
								}}
								class="h-10 w-full rounded-[var(--radius-sm)] border bg-[var(--surface)] px-3 text-sm text-[var(--text)] placeholder:text-[var(--text-muted)]/70 transition-colors focus:outline-none focus:ring-2 focus:ring-offset-0 {fieldErrors.description
									? 'border-[var(--danger)] focus:border-[var(--danger)] focus:ring-[var(--danger)]/30'
									: 'border-[var(--border)] focus:border-[var(--brand-text)] focus:ring-[var(--brand)]/40'}"
							/>
							{#if fieldErrors.description}
								<p id="tx-description-error" class="text-xs font-medium text-[var(--danger)]" role="alert">
									{fieldErrors.description}
								</p>
							{:else}
								<p id="tx-description-helper" class="text-xs text-[var(--text-muted)]">
									Essa mensagem aparecerá no extrato. Máximo de {currentMeta.descriptionMax} caracteres.
								</p>
							{/if}
						</div>

						<div class="flex justify-end pt-2">
							<Button type="submit" variant="primary" size="lg">
								Revisar operação
							</Button>
						</div>
					</form>
				{:else}
					<div class="flex flex-col gap-5">
						<div class="flex flex-col gap-1">
							<h2 class="text-base font-semibold text-[var(--text)]">
								Confira antes de confirmar
							</h2>
							<p class="text-sm text-[var(--text-muted)]">
								Verifique os dados abaixo. Após a confirmação, a movimentação será registrada imediatamente.
							</p>
						</div>

						<dl
							class="divide-y divide-[var(--border)] rounded-[var(--radius-md)] border border-[var(--border)] bg-[var(--surface-muted)]/50 text-sm"
						>
							<div class="flex items-center justify-between gap-4 px-4 py-3">
								<dt class="text-[var(--text-muted)]">Operação</dt>
								<dd class="font-medium text-[var(--text)]">{currentMeta.actionLabel}</dd>
							</div>
							<div class="flex items-center justify-between gap-4 px-4 py-3">
								<dt class="text-[var(--text-muted)]">Valor</dt>
								<dd class="text-base font-semibold tabular-nums text-[var(--text)]">
									{Number.isFinite(parsedAmount) ? formatBRL(parsedAmount) : '—'}
								</dd>
							</div>
							{#if operation === 'transfer'}
								<div class="flex items-center justify-between gap-4 px-4 py-3">
									<dt class="text-[var(--text-muted)]">Conta de destino</dt>
									<dd class="break-all text-right font-mono text-xs text-[var(--text)]">
										{destinationId.trim()}
									</dd>
								</div>
							{/if}
							<div class="flex items-center justify-between gap-4 px-4 py-3">
								<dt class="text-[var(--text-muted)]">Descrição</dt>
								<dd class="text-right text-[var(--text)]">{description.trim()}</dd>
							</div>
							<div class="flex items-center justify-between gap-4 px-4 py-3">
								<dt class="flex items-center gap-1.5 text-[var(--text-muted)]">
									<ShieldCheck class="h-4 w-4 text-[var(--brand-text)]" />
									Chave de idempotência
								</dt>
								<dd class="font-mono text-xs text-[var(--text-muted)]" title={idempotencyKey}>
									{shortIdempotencyKey}
								</dd>
							</div>
						</dl>

						{#if submitError}
							<div
								role="alert"
								class="flex items-start gap-2.5 rounded-[var(--radius-md)] border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]"
							>
								<AlertCircle class="mt-0.5 h-4 w-4 shrink-0" />
								<p>{submitError}</p>
							</div>
						{/if}

						<div class="flex flex-col-reverse gap-3 pt-1 sm:flex-row sm:items-center sm:justify-between">
							<Button variant="secondary" disabled={submitting} onclick={handleBackToEdit}>
								<ArrowLeft class="h-4 w-4" />
								Voltar e editar
							</Button>
							<Button
								variant="primary"
								size="lg"
								loading={submitting}
								onclick={handleConfirm}
							>
								{submitting ? 'Processando...' : currentMeta.confirmLabel}
							</Button>
						</div>
					</div>
				{/if}
			</Card>
		{/if}
	{/if}
</div>
