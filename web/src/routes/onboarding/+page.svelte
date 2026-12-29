<script lang="ts">
	import Icon from '@iconify/svelte';
	import { apiClient, ApiError } from '$lib/api/client';
	import DocumentKycStep from '$lib/components/onboarding/DocumentKycStep.svelte';
	import { Badge, Button, Card, Input, ProgressSteps, type StepItem } from '$lib/components/ui';
	import { accountStore } from '$lib/state/account.svelte';
	import {
		normalizeKycVerdict,
		type DocumentValidationResult,
		type KycVerdict
	} from '$lib/types/api';

	const steps: StepItem[] = [
		{ label: 'CNPJ' },
		{ label: 'Empresa' },
		{ label: 'Documento' },
		{ label: 'Confirmação' }
	];

	let currentStep = $state(0);

	let cnpj = $state('');
	let cnpjError = $state<string | null>(null);

	let agencia = $state('0001');
	let razaoSocial = $state('');
	let agenciaError = $state<string | null>(null);
	let razaoSocialError = $state<string | null>(null);

	let fileName = $state<string | null>(null);
	let fileKey = $state<string | null>(null);
	let validationResult = $state<DocumentValidationResult | null>(null);

	let submitting = $state(false);
	let submitError = $state<string | null>(null);
	let createdAccountId = $state<string | null>(null);

	const cnpjDigits = $derived(cnpj.replace(/\D/g, ''));
	const agenciaDigits = $derived(agencia.replace(/\D/g, ''));
	const kycVerdict = $derived<KycVerdict | null>(
		validationResult ? normalizeKycVerdict(validationResult.verdict) : null
	);

	const canProceedFromDocument = $derived(
		Boolean(fileKey && validationResult && kycVerdict !== 'Rejected')
	);

	function formatCnpj(raw: string): string {
		const digits = raw.replace(/\D/g, '').slice(0, 14);
		if (digits.length <= 2) return digits;
		if (digits.length <= 5) return `${digits.slice(0, 2)}.${digits.slice(2)}`;
		if (digits.length <= 8) return `${digits.slice(0, 2)}.${digits.slice(2, 5)}.${digits.slice(5)}`;
		if (digits.length <= 12) {
			return `${digits.slice(0, 2)}.${digits.slice(2, 5)}.${digits.slice(5, 8)}/${digits.slice(8)}`;
		}
		return `${digits.slice(0, 2)}.${digits.slice(2, 5)}.${digits.slice(5, 8)}/${digits.slice(8, 12)}-${digits.slice(12)}`;
	}

	function handleCnpjInput(event: Event): void {
		const input = event.currentTarget as HTMLInputElement;
		const formatted = formatCnpj(input.value);
		cnpj = formatted;
		input.value = formatted;
		if (cnpjError) cnpjError = null;
	}

	function handleAgenciaInput(event: Event): void {
		const input = event.currentTarget as HTMLInputElement;
		const digits = input.value.replace(/\D/g, '').slice(0, 4);
		agencia = digits;
		input.value = digits;
		if (agenciaError) agenciaError = null;
	}

	function validateStep1(): boolean {
		if (cnpjDigits.length !== 14) {
			cnpjError = 'Informe os 14 números do CNPJ.';
			return false;
		}
		cnpjError = null;
		return true;
	}

	function validateStep2(): boolean {
		let valid = true;
		if (agenciaDigits.length !== 4) {
			agenciaError = 'Informe 4 dígitos.';
			valid = false;
		} else {
			agenciaError = null;
		}
		if (razaoSocial.trim().length < 3) {
			razaoSocialError = 'Informe a razão social.';
			valid = false;
		} else {
			razaoSocialError = null;
		}
		return valid;
	}

	function handleNext(): void {
		if (currentStep === 0 && !validateStep1()) return;
		if (currentStep === 1 && !validateStep2()) return;
		if (currentStep === 2 && !canProceedFromDocument) return;
		submitError = null;
		currentStep = Math.min(currentStep + 1, steps.length - 1);
	}

	function handleBack(): void {
		submitError = null;
		currentStep = Math.max(currentStep - 1, 0);
	}

	function verdictLabel(verdict: KycVerdict): string {
		if (verdict === 'Approved') return 'Aprovado';
		if (verdict === 'NeedsReview') return 'Em revisão';
		return 'Recusado';
	}

	function verdictVariant(verdict: KycVerdict): 'success' | 'warning' | 'danger' {
		if (verdict === 'Approved') return 'success';
		if (verdict === 'NeedsReview') return 'warning';
		return 'danger';
	}

	async function handleConfirmOpenAccount(): Promise<void> {
		if (!fileKey || submitting) return;
		submitting = true;
		submitError = null;

		try {
			const accountId = await apiClient.openAccount({
				cnpj: cnpjDigits,
				agencia: agenciaDigits,
				imagemDocumento: fileKey
			});
			accountStore.setAccountId(accountId);
			createdAccountId = accountId;

			const [accountResult, balanceResult] = await Promise.allSettled([
				apiClient.getAccountById(accountId),
				apiClient.getBalance(accountId)
			]);
			if (accountResult.status === 'fulfilled' && accountResult.value) {
				accountStore.setAccount(accountResult.value);
			}
			if (balanceResult.status === 'fulfilled' && balanceResult.value) {
				accountStore.setBalance(balanceResult.value);
			}
		} catch (err) {
			submitError =
				err instanceof ApiError
					? err.message
					: 'Não foi possível concluir a abertura da conta.';
		} finally {
			submitting = false;
		}
	}
</script>

<svelte:head>
	<title>Abrir conta — InovaBank</title>
</svelte:head>

<div class="mx-auto flex w-full max-w-2xl flex-col gap-6">
	<h1 class="text-2xl font-semibold tracking-tight text-[var(--text)]">Abrir conta</h1>

	<ProgressSteps {steps} currentStep={createdAccountId ? steps.length : currentStep} />

	{#if createdAccountId}
		<Card class="flex flex-col items-center gap-5 py-12 text-center">
			<Icon icon="solar:check-circle-linear" class="h-12 w-12 text-[var(--brand-text)]" />
			<div class="space-y-1">
				<h2 class="text-xl font-semibold text-[var(--text)]">Conta aberta</h2>
				<p class="text-sm text-[var(--text-muted)]">
					{razaoSocial} · Ag. {agenciaDigits}
				</p>
			</div>
			<a
				href="/"
				class="inline-flex h-11 items-center justify-center gap-2 rounded-lg bg-[var(--brand)] px-6 text-sm font-semibold text-[var(--brand-contrast)] hover:bg-[var(--brand-hover)]"
			>
				Ir para o início
				<Icon icon="solar:arrow-right-linear" class="h-4 w-4" />
			</a>
		</Card>
	{:else}
		<Card class="flex flex-col gap-6 p-7">
			{#if currentStep === 0}
				<form
					class="space-y-6"
					onsubmit={(e) => {
						e.preventDefault();
						handleNext();
					}}
				>
					<div>
						<h2 class="text-lg font-semibold text-[var(--text)]">Qual é o CNPJ?</h2>
						<p class="mt-1 text-sm text-[var(--text-muted)]">
							Digite os 14 números da sua empresa.
						</p>
					</div>

					<Input
						id="cnpj"
						label="CNPJ"
						type="text"
						inputmode="numeric"
						placeholder="00.000.000/0000-00"
						maxlength={18}
						value={cnpj}
						oninput={handleCnpjInput}
						error={cnpjError}
						autocomplete="off"
					/>

					<div class="flex justify-end pt-2">
						<Button type="submit" size="lg">
							Continuar
							<Icon icon="solar:arrow-right-linear" class="h-4 w-4" />
						</Button>
					</div>
				</form>
			{:else if currentStep === 1}
				<form
					class="space-y-5"
					onsubmit={(e) => {
						e.preventDefault();
						handleNext();
					}}
				>
					<div>
						<h2 class="text-lg font-semibold text-[var(--text)]">Dados da empresa</h2>
						<p class="mt-1 text-sm text-[var(--text-muted)]">
							Informe como consta no cartão CNPJ ou contrato social.
						</p>
					</div>

					<div class="grid gap-4 sm:grid-cols-3">
						<Input
							id="agencia"
							label="Agência"
							type="text"
							inputmode="numeric"
							placeholder="0001"
							maxlength={4}
							value={agencia}
							oninput={handleAgenciaInput}
							error={agenciaError}
						/>
						<div class="sm:col-span-2">
							<Input
								id="razao-social"
								label="Razão social"
								type="text"
								placeholder="Nome da empresa"
								bind:value={razaoSocial}
								oninput={() => {
									if (razaoSocialError) razaoSocialError = null;
								}}
								error={razaoSocialError}
							/>
						</div>
					</div>

					<div class="flex items-center justify-between pt-2">
						<Button variant="secondary" onclick={handleBack}>Voltar</Button>
						<Button type="submit" size="lg">
							Continuar
							<Icon icon="solar:arrow-right-linear" class="h-4 w-4" />
						</Button>
					</div>
				</form>
			{:else if currentStep === 2}
				<div class="space-y-1">
					<h2 class="text-lg font-semibold text-[var(--text)]">Documento</h2>
					<p class="text-sm text-[var(--text-muted)]">
						Envie um PDF, JPG ou PNG legível do contrato social ou cartão CNPJ.
					</p>
				</div>

				<DocumentKycStep
					{cnpjDigits}
					{razaoSocial}
					{fileName}
					{fileKey}
					{validationResult}
					onValidated={(payload) => {
						fileName = payload.fileName;
						fileKey = payload.fileKey;
						validationResult = payload.result;
					}}
					onReset={() => {
						fileName = null;
						fileKey = null;
						validationResult = null;
					}}
				/>

				<div class="flex items-center justify-between pt-2">
					<Button variant="secondary" onclick={handleBack}>Voltar</Button>
					<Button size="lg" disabled={!canProceedFromDocument} onclick={handleNext}>
						Continuar
						<Icon icon="solar:arrow-right-linear" class="h-4 w-4" />
					</Button>
				</div>
			{:else}
				<div class="space-y-1">
					<h2 class="text-lg font-semibold text-[var(--text)]">Revise os dados</h2>
					<p class="text-sm text-[var(--text-muted)]">
						Confira antes de concluir a abertura.
					</p>
				</div>

				<dl class="divide-y divide-[var(--border)] rounded-xl border border-[var(--border)] text-sm">
					<div class="flex justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">CNPJ</dt>
						<dd class="font-medium tabular-nums text-[var(--text)]">{cnpj}</dd>
					</div>
					<div class="flex justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">Agência</dt>
						<dd class="font-medium tabular-nums text-[var(--text)]">{agenciaDigits}</dd>
					</div>
					<div class="flex justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">Razão social</dt>
						<dd class="font-medium text-[var(--text)]">{razaoSocial.trim()}</dd>
					</div>
					<div class="flex items-center justify-between gap-4 px-4 py-3">
						<dt class="text-[var(--text-muted)]">Conferência de dados</dt>
						<dd>
							{#if kycVerdict}
								<Badge variant={verdictVariant(kycVerdict)}>{verdictLabel(kycVerdict)}</Badge>
							{:else}
								—
							{/if}
						</dd>
					</div>
				</dl>

				{#if submitError}
					<p
						class="rounded-lg border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]"
						role="alert"
					>
						{submitError}
					</p>
				{/if}

				<div class="flex items-center justify-between pt-2">
					<Button variant="secondary" disabled={submitting} onclick={handleBack}>Voltar</Button>
					<Button size="lg" loading={submitting} onclick={handleConfirmOpenAccount}>
						Abrir conta
					</Button>
				</div>
			{/if}
		</Card>
	{/if}
</div>
