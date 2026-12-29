<script lang="ts">
	import {
		AlertTriangle,
		ArrowLeft,
		ArrowRight,
		Building2,
		CheckCircle2,
		FileCheck2,
		Landmark,
		ShieldCheck,
		XCircle
	} from 'lucide-svelte';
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
		{ label: 'CNPJ', description: 'Identificação' },
		{ label: 'Empresa', description: 'Agência e razão social' },
		{ label: 'Documento & IA', description: 'Validação KYC' },
		{ label: 'Confirmação', description: 'Revisar e concluir' }
	];

	let currentStep = $state(0);

	// Step 1
	let cnpj = $state('');
	let cnpjError = $state<string | null>(null);

	// Step 2
	let agencia = $state('0001');
	let razaoSocial = $state('');
	let agenciaError = $state<string | null>(null);
	let razaoSocialError = $state<string | null>(null);

	// Step 3
	let fileName = $state<string | null>(null);
	let fileKey = $state<string | null>(null);
	let validationResult = $state<DocumentValidationResult | null>(null);

	// Step 4 / submit
	let submitting = $state(false);
	let submitError = $state<string | null>(null);
	let createdAccountId = $state<string | null>(null);
	let syncWarning = $state<string | null>(null);

	const cnpjDigits = $derived(cnpj.replace(/\D/g, ''));
	const agenciaDigits = $derived(agencia.replace(/\D/g, ''));
	const kycVerdict = $derived<KycVerdict | null>(
		validationResult ? normalizeKycVerdict(validationResult.verdict) : null
	);

	const canProceedFromKyc = $derived(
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
		if (cnpjError) {
			cnpjError = null;
		}
	}

	function handleAgenciaInput(event: Event): void {
		const input = event.currentTarget as HTMLInputElement;
		const digits = input.value.replace(/\D/g, '').slice(0, 4);
		agencia = digits;
		input.value = digits;
		if (agenciaError) {
			agenciaError = null;
		}
	}

	function validateStep1(): boolean {
		if (cnpjDigits.length !== 14) {
			cnpjError = 'Informe um CNPJ válido com 14 dígitos.';
			return false;
		}
		cnpjError = null;
		return true;
	}

	function validateStep2(): boolean {
		let valid = true;

		if (agenciaDigits.length !== 4) {
			agenciaError = 'A agência deve conter exatamente 4 dígitos.';
			valid = false;
		} else {
			agenciaError = null;
		}

		if (razaoSocial.trim().length < 3) {
			razaoSocialError = 'Informe a razão social completa para a conferência do documento.';
			valid = false;
		} else {
			razaoSocialError = null;
		}

		return valid;
	}

	function handleNext(): void {
		if (currentStep === 0 && !validateStep1()) return;
		if (currentStep === 1 && !validateStep2()) return;
		if (currentStep === 2 && !canProceedFromKyc) return;
		submitError = null;
		currentStep = Math.min(currentStep + 1, steps.length - 1);
	}

	function handleBack(): void {
		submitError = null;
		currentStep = Math.max(currentStep - 1, 0);
	}

	function handleDocumentValidated(payload: {
		fileName: string;
		fileKey: string;
		result: DocumentValidationResult;
	}): void {
		fileName = payload.fileName;
		fileKey = payload.fileKey;
		validationResult = payload.result;
	}

	function handleDocumentReset(): void {
		fileName = null;
		fileKey = null;
		validationResult = null;
	}

	function verdictLabel(verdict: KycVerdict): string {
		if (verdict === 'Approved') return 'Aprovado';
		if (verdict === 'NeedsReview') return 'Revisão necessária';
		return 'Rejeitado';
	}

	function verdictBadgeVariant(verdict: KycVerdict): 'success' | 'warning' | 'danger' {
		if (verdict === 'Approved') return 'success';
		if (verdict === 'NeedsReview') return 'warning';
		return 'danger';
	}

	async function handleConfirmOpenAccount(): Promise<void> {
		if (!fileKey || submitting) return;

		submitting = true;
		submitError = null;
		syncWarning = null;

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
			if (accountResult.status === 'rejected' || balanceResult.status === 'rejected') {
				syncWarning =
					'Sua conta foi aberta! Os dados de saldo podem levar alguns segundos para aparecer no painel.';
			}
		} catch (err) {
			if (err instanceof ApiError) {
				submitError = err.message;
			} else if (err instanceof Error) {
				submitError = `Não foi possível concluir a abertura da conta. (${err.message})`;
			} else {
				submitError = 'Ocorreu um erro inesperado ao abrir a conta. Tente novamente.';
			}
		} finally {
			submitting = false;
		}
	}
</script>

<svelte:head>
	<title>Abrir conta PJ — InovaBank</title>
</svelte:head>

<div class="mx-auto flex w-full max-w-3xl flex-col gap-6">
	<header class="space-y-1.5">
		<div class="flex items-center gap-2">
			<Badge variant="brand">Conta PJ Digital</Badge>
		</div>
		<h1 class="text-2xl font-bold tracking-tight text-[var(--text)]">
			Abra a conta da sua empresa
		</h1>
		<p class="text-sm text-[var(--text-muted)]">
			Em poucos passos validamos seus documentos com IA e deixamos sua conta pronta para uso.
		</p>
	</header>

	<Card class="p-4 sm:p-5">
		<ProgressSteps {steps} currentStep={createdAccountId ? steps.length : currentStep} />
	</Card>

	{#if createdAccountId}
		<Card class="flex flex-col items-center gap-5 py-10 text-center">
			<div
				class="flex h-14 w-14 items-center justify-center rounded-full bg-[var(--brand-soft)] text-[var(--brand-text)]"
			>
				<CheckCircle2 class="h-8 w-8" />
			</div>

			<div class="max-w-md space-y-2">
				<h2 class="text-xl font-bold text-[var(--text)]">Conta PJ criada com sucesso!</h2>
				<p class="text-sm text-[var(--text-muted)]">
					A conta da empresa <strong>{razaoSocial}</strong> já está registrada e vinculada ao seu
					navegador.
				</p>
			</div>

			<div
				class="w-full max-w-md rounded-[var(--radius-md)] border border-[var(--border)] bg-[var(--surface-muted)]/60 p-4 text-left text-xs space-y-2"
			>
				<div class="flex items-center justify-between gap-2">
					<span class="text-[var(--text-muted)]">ID da conta</span>
					<span class="font-mono font-medium text-[var(--text)] truncate">{createdAccountId}</span>
				</div>
				<div class="flex items-center justify-between gap-2">
					<span class="text-[var(--text-muted)]">CNPJ</span>
					<span class="font-medium text-[var(--text)]">{cnpj}</span>
				</div>
				<div class="flex items-center justify-between gap-2">
					<span class="text-[var(--text-muted)]">Agência</span>
					<span class="font-medium text-[var(--text)]">{agenciaDigits}</span>
				</div>
			</div>

			{#if syncWarning}
				<p
					class="max-w-md rounded-[var(--radius-sm)] border border-[var(--warning)]/30 bg-[var(--warning-soft)]/50 px-3.5 py-2 text-xs text-[var(--text)]"
				>
					{syncWarning}
				</p>
			{/if}

			<a
				href="/"
				class="inline-flex h-11 items-center justify-center gap-2 rounded-[var(--radius-md)] bg-[var(--brand)] px-6 text-sm font-semibold text-[var(--brand-contrast)] transition-colors hover:bg-[var(--brand-hover)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)]"
			>
				Ir para o Dashboard
				<ArrowRight class="h-4 w-4" />
			</a>
		</Card>
	{:else}
		<Card class="flex flex-col gap-6">
			{#if currentStep === 0}
				<div class="space-y-1">
					<div class="flex items-center gap-2 text-[var(--brand-text)]">
						<Building2 class="h-5 w-5" />
						<h2 class="text-lg font-semibold text-[var(--text)]">Qual é o CNPJ da empresa?</h2>
					</div>
					<p class="text-sm text-[var(--text-muted)]">
						Vamos buscar os dados da sua empresa automaticamente.
					</p>
				</div>

				<form
					class="space-y-6"
					onsubmit={(event) => {
						event.preventDefault();
						handleNext();
					}}
				>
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
						helperText="Digite apenas os 14 números — a máscara é aplicada automaticamente."
						autocomplete="off"
					/>

					<div class="flex items-center justify-end border-t border-[var(--border)] pt-5">
						<Button type="submit" size="lg">
							Continuar
							<ArrowRight class="h-4 w-4" />
						</Button>
					</div>
				</form>
			{:else if currentStep === 1}
				<div class="space-y-1">
					<div class="flex items-center gap-2 text-[var(--brand-text)]">
						<Landmark class="h-5 w-5" />
						<h2 class="text-lg font-semibold text-[var(--text)]">Dados da empresa</h2>
					</div>
					<p class="text-sm text-[var(--text-muted)]">
						Essas informações serão usadas para conferir o documento societário na próxima etapa.
					</p>
				</div>

				<form
					class="space-y-5"
					onsubmit={(event) => {
						event.preventDefault();
						handleNext();
					}}
				>
					<div class="grid gap-4 sm:grid-cols-3">
						<div class="sm:col-span-1">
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
								helperText="4 dígitos (padrão 0001)."
							/>
						</div>
						<div class="sm:col-span-2">
							<Input
								id="razao-social"
								label="Razão Social"
								type="text"
								placeholder="Ex.: Inova Tecnologia LTDA"
								bind:value={razaoSocial}
								oninput={() => {
									if (razaoSocialError) razaoSocialError = null;
								}}
								error={razaoSocialError}
								helperText="Conforme consta no Contrato Social ou Cartão CNPJ."
							/>
						</div>
					</div>

					<div
						class="rounded-[var(--radius-md)] border border-[var(--border)] bg-[var(--surface-muted)]/50 px-4 py-3 text-xs text-[var(--text-muted)]"
					>
						CNPJ informado: <strong class="text-[var(--text)]">{cnpj}</strong>
					</div>

					<div class="flex items-center justify-between border-t border-[var(--border)] pt-5">
						<Button variant="secondary" onclick={handleBack}>
							<ArrowLeft class="h-4 w-4" />
							Voltar
						</Button>
						<Button type="submit" size="lg">
							Ir para documento
							<ArrowRight class="h-4 w-4" />
						</Button>
					</div>
				</form>
			{:else if currentStep === 2}
				<div class="space-y-1">
					<div class="flex items-center gap-2 text-[var(--brand-text)]">
						<FileCheck2 class="h-5 w-5" />
						<h2 class="text-lg font-semibold text-[var(--text)]">Envio de documento & IA (KYC)</h2>
					</div>
					<p class="text-sm text-[var(--text-muted)]">
						Envie um documento da empresa para validação instantânea com inteligência artificial.
					</p>
				</div>

				<DocumentKycStep
					{cnpjDigits}
					{razaoSocial}
					{fileName}
					{fileKey}
					{validationResult}
					onValidated={handleDocumentValidated}
					onReset={handleDocumentReset}
				/>

				<div class="flex items-center justify-between border-t border-[var(--border)] pt-5">
					<Button variant="secondary" onclick={handleBack}>
						<ArrowLeft class="h-4 w-4" />
						Voltar
					</Button>
					<Button size="lg" disabled={!canProceedFromKyc} onclick={handleNext}>
						Revisar e concluir
						<ArrowRight class="h-4 w-4" />
					</Button>
				</div>
			{:else if currentStep === 3}
				<div class="space-y-1">
					<div class="flex items-center gap-2 text-[var(--brand-text)]">
						<ShieldCheck class="h-5 w-5" />
						<h2 class="text-lg font-semibold text-[var(--text)]">Revise os dados da abertura</h2>
					</div>
					<p class="text-sm text-[var(--text-muted)]">
						Confira se tudo está correto antes de concluir a abertura da sua conta PJ.
					</p>
				</div>

				<dl
					class="divide-y divide-[var(--border)] rounded-[var(--radius-lg)] border border-[var(--border)] bg-[var(--surface-muted)]/30"
				>
					<div class="grid gap-1 px-4 py-3.5 sm:grid-cols-3 sm:items-center">
						<dt class="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">
							CNPJ
						</dt>
						<dd class="text-sm font-semibold text-[var(--text)] sm:col-span-2">{cnpj}</dd>
					</div>
					<div class="grid gap-1 px-4 py-3.5 sm:grid-cols-3 sm:items-center">
						<dt class="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">
							Agência
						</dt>
						<dd class="text-sm font-semibold text-[var(--text)] sm:col-span-2">{agenciaDigits}</dd>
					</div>
					<div class="grid gap-1 px-4 py-3.5 sm:grid-cols-3 sm:items-center">
						<dt class="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">
							Razão Social
						</dt>
						<dd class="text-sm font-semibold text-[var(--text)] sm:col-span-2">
							{razaoSocial.trim()}
						</dd>
					</div>
					<div class="grid gap-1 px-4 py-3.5 sm:grid-cols-3 sm:items-center">
						<dt class="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">
							Chave do arquivo
						</dt>
						<dd class="break-all font-mono text-xs text-[var(--text)] sm:col-span-2">
							{fileKey ?? '—'}
						</dd>
					</div>
					<div class="grid gap-1 px-4 py-3.5 sm:grid-cols-3 sm:items-center">
						<dt class="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">
							Validação IA (KYC)
						</dt>
						<dd class="sm:col-span-2">
							{#if kycVerdict}
								<div class="flex flex-wrap items-center gap-2">
									<Badge variant={verdictBadgeVariant(kycVerdict)}>
										{verdictLabel(kycVerdict)}
									</Badge>
									{#if validationResult?.documentType}
										<span class="text-xs text-[var(--text-muted)]">
											{validationResult.documentType}
										</span>
									{/if}
								</div>
							{:else}
								<span class="text-sm text-[var(--text-muted)]">—</span>
							{/if}
						</dd>
					</div>
				</dl>

				{#if kycVerdict === 'NeedsReview'}
					<div
						class="flex items-start gap-2.5 rounded-[var(--radius-md)] border border-[var(--warning)]/35 bg-[var(--warning-soft)]/55 p-3.5 text-xs text-[var(--text)]"
					>
						<AlertTriangle class="mt-0.5 h-4 w-4 shrink-0 text-[var(--warning)]" />
						<p>
							A análise de IA sinalizou <strong>Revisão necessária</strong>. Você pode concluir a
							abertura agora e acompanhar a confirmação posteriormente.
						</p>
					</div>
				{/if}

				{#if submitError}
					<div
						class="flex items-start gap-2.5 rounded-[var(--radius-md)] border border-[var(--danger)]/35 bg-[var(--danger-soft)]/55 p-3.5 text-sm text-[var(--text)]"
						role="alert"
					>
						<XCircle class="mt-0.5 h-4 w-4 shrink-0 text-[var(--danger)]" />
						<div>
							<p class="font-semibold text-[var(--danger)]">Não foi possível abrir a conta</p>
							<p class="text-xs text-[var(--text)]">{submitError}</p>
						</div>
					</div>
				{/if}

				<div class="flex flex-wrap items-center justify-between gap-3 border-t border-[var(--border)] pt-5">
					<Button variant="secondary" disabled={submitting} onclick={handleBack}>
						<ArrowLeft class="h-4 w-4" />
						Voltar
					</Button>
					<Button size="lg" loading={submitting} onclick={handleConfirmOpenAccount}>
						Concluir abertura da conta
					</Button>
				</div>
			{/if}
		</Card>
	{/if}
</div>
