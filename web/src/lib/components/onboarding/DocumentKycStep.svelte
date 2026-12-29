<script lang="ts">
	import {
		AlertTriangle,
		CheckCircle2,
		FileText,
		Loader2,
		RefreshCw,
		ShieldCheck,
		Sparkles,
		UploadCloud,
		XCircle
	} from 'lucide-svelte';
	import { apiClient, ApiError } from '$lib/api/client';
	import { Badge, Button } from '$lib/components/ui';
	import {
		normalizeKycVerdict,
		type DocumentValidationResult,
		type KycVerdict
	} from '$lib/types/api';

	type Stage = 'idle' | 'requesting_url' | 'uploading' | 'validating' | 'done' | 'error';

	interface Props {
		cnpjDigits: string;
		razaoSocial: string;
		fileName?: string | null;
		fileKey?: string | null;
		validationResult?: DocumentValidationResult | null;
		onValidated: (payload: {
			fileName: string;
			fileKey: string;
			result: DocumentValidationResult;
		}) => void;
		onReset: () => void;
	}

	let {
		cnpjDigits,
		razaoSocial,
		fileName = null,
		fileKey = null,
		validationResult = null,
		onValidated,
		onReset
	}: Props = $props();

	const ALLOWED_MIME_TYPES = new Set(['application/pdf', 'image/jpeg', 'image/png']);
	const ALLOWED_EXTENSIONS = /\.(pdf|jpe?g|png)$/i;
	const MAX_FILE_SIZE_BYTES = 10 * 1024 * 1024; // 10 MB

	let isDragging = $state(false);
	let stage = $state<Stage>('idle');
	let errorMessage = $state<string | null>(null);
	let selectedFileName = $state<string | null>(null);
	let fileInputEl: HTMLInputElement | undefined = $state();

	const isBusy = $derived(
		stage === 'requesting_url' || stage === 'uploading' || stage === 'validating'
	);

	const normalizedVerdict = $derived<KycVerdict | null>(
		validationResult ? normalizeKycVerdict(validationResult.verdict) : null
	);

	const displayFileName = $derived(selectedFileName ?? fileName);

	function resolveContentType(file: File): string {
		if (ALLOWED_MIME_TYPES.has(file.type)) {
			return file.type;
		}
		const lower = file.name.toLowerCase();
		if (lower.endsWith('.pdf')) return 'application/pdf';
		if (lower.endsWith('.png')) return 'image/png';
		return 'image/jpeg';
	}

	function validateFile(file: File): string | null {
		const validMime = ALLOWED_MIME_TYPES.has(file.type);
		const validExt = ALLOWED_EXTENSIONS.test(file.name);
		if (!validMime && !validExt) {
			return 'Formato não suportado. Envie um arquivo PDF, JPG ou PNG.';
		}
		if (file.size === 0) {
			return 'O arquivo selecionado está vazio.';
		}
		if (file.size > MAX_FILE_SIZE_BYTES) {
			return 'O arquivo ultrapassa o limite de 10 MB.';
		}
		return null;
	}

	async function processFile(file: File): Promise<void> {
		errorMessage = null;

		const fileError = validateFile(file);
		if (fileError) {
			stage = 'error';
			errorMessage = fileError;
			return;
		}

		selectedFileName = file.name;
		const contentType = resolveContentType(file);

		try {
			stage = 'requesting_url';
			const upload = await apiClient.generateUploadUrl({
				fileName: file.name,
				contentType
			});

			stage = 'uploading';
			await apiClient.uploadFileToPresignedUrl(upload.uploadUrl, file, contentType);

			stage = 'validating';
			const result = await apiClient.validateDocument({
				fileKey: upload.fileKey,
				cnpj: cnpjDigits,
				razaoSocial: razaoSocial.trim()
			});

			stage = 'done';
			onValidated({
				fileName: file.name,
				fileKey: upload.fileKey,
				result
			});
		} catch (err) {
			stage = 'error';
			if (err instanceof ApiError) {
				errorMessage = err.message;
			} else if (err instanceof Error) {
				errorMessage = `Não foi possível validar o documento agora. Tente novamente. (${err.message})`;
			} else {
				errorMessage = 'Ocorreu um erro inesperado ao enviar o documento. Tente novamente.';
			}
		}
	}

	function handleFileChange(event: Event): void {
		const input = event.currentTarget as HTMLInputElement;
		const file = input.files?.[0];
		if (file) {
			void processFile(file);
		}
		input.value = '';
	}

	function handleDrop(event: DragEvent): void {
		event.preventDefault();
		isDragging = false;
		if (isBusy) return;
		const file = event.dataTransfer?.files?.[0];
		if (file) {
			void processFile(file);
		}
	}

	function handleDragOver(event: DragEvent): void {
		event.preventDefault();
		if (!isBusy) {
			isDragging = true;
		}
	}

	function handleDragLeave(): void {
		isDragging = false;
	}

	function openFilePicker(): void {
		if (!isBusy) {
			fileInputEl?.click();
		}
	}

	function handleReplace(): void {
		stage = 'idle';
		errorMessage = null;
		selectedFileName = null;
		onReset();
	}

	function verdictMeta(verdict: KycVerdict): {
		label: string;
		badgeVariant: 'success' | 'warning' | 'danger';
		boxClasses: string;
		title: string;
		subtitle: string;
	} {
		if (verdict === 'Approved') {
			return {
				label: 'Aprovado',
				badgeVariant: 'success',
				boxClasses: 'border-[var(--success)]/30 bg-[var(--success-soft)]/50',
				title: 'Documento validado pela IA',
				subtitle: 'Os dados conferem com as informações da empresa. Você já pode continuar.'
			};
		}
		if (verdict === 'NeedsReview') {
			return {
				label: 'Revisão necessária',
				badgeVariant: 'warning',
				boxClasses: 'border-[var(--warning)]/35 bg-[var(--warning-soft)]/60',
				title: 'Documento enviado para revisão',
				subtitle:
					'Nossa IA identificou pontos que merecem atenção. Você pode continuar mesmo assim ou enviar um novo arquivo mais nítido.'
			};
		}
		return {
			label: 'Rejeitado',
			badgeVariant: 'danger',
			boxClasses: 'border-[var(--danger)]/35 bg-[var(--danger-soft)]/55',
			title: 'Não foi possível aprovar este documento',
			subtitle: 'Verifique os motivos abaixo e envie um novo arquivo para tentar novamente.'
		};
	}

	const stageSteps = [
		{ id: 'requesting_url', label: 'Preparando envio seguro' },
		{ id: 'uploading', label: 'Enviando arquivo' },
		{ id: 'validating', label: 'Analisando documento com IA (Gemini)' }
	] as const;

	function isStageDone(stepId: (typeof stageSteps)[number]['id']): boolean {
		if (stage === 'done') return true;
		const order = ['requesting_url', 'uploading', 'validating'];
		return order.indexOf(stepId) < order.indexOf(stage);
	}
</script>

<div class="flex flex-col gap-5">
	<input
		bind:this={fileInputEl}
		type="file"
		accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png"
		class="sr-only"
		onchange={handleFileChange}
		aria-label="Selecionar documento da empresa"
	/>

	{#if !validationResult && !isBusy}
		<div
			role="button"
			tabindex="0"
			ondragover={handleDragOver}
			ondragleave={handleDragLeave}
			ondrop={handleDrop}
			onclick={openFilePicker}
			onkeydown={(event) => {
				if (event.key === 'Enter' || event.key === ' ') {
					event.preventDefault();
					openFilePicker();
				}
			}}
			class="group flex flex-col items-center justify-center gap-3 rounded-[var(--radius-lg)] border-2 border-dashed px-6 py-10 text-center transition-colors cursor-pointer focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand)] {isDragging
				? 'border-[var(--brand)] bg-[var(--brand-soft)]'
				: 'border-[var(--border)] bg-[var(--surface-muted)]/50 hover:border-[var(--brand-text)]/60 hover:bg-[var(--surface-muted)]'}"
		>
			<div
				class="flex h-12 w-12 items-center justify-center rounded-full bg-[var(--brand-soft)] text-[var(--brand-text)] transition-transform group-hover:scale-105"
			>
				<UploadCloud class="h-6 w-6" />
			</div>

			<div class="space-y-1">
				<p class="text-sm font-semibold text-[var(--text)]">
					Arraste o documento aqui ou clique para selecionar
				</p>
				<p class="text-xs text-[var(--text-muted)]">
					Aceitamos Contrato Social, Cartão CNPJ ou alteração contratual em PDF, JPG ou PNG (máx.
					10 MB).
				</p>
			</div>

			<div class="pt-1">
				<span
					class="inline-flex items-center gap-1.5 rounded-full bg-[var(--surface)] px-3 py-1 text-xs font-medium text-[var(--text-muted)] border border-[var(--border)]"
				>
					<Sparkles class="h-3.5 w-3.5 text-[var(--brand-text)]" />
					Conferência automática via IA
				</span>
			</div>
		</div>
	{/if}

	{#if isBusy}
		<div
			class="rounded-[var(--radius-lg)] border border-[var(--border)] bg-[var(--surface-muted)]/40 p-5"
			role="status"
			aria-live="polite"
		>
			<div class="mb-4 flex items-center gap-3">
				<div
					class="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-[var(--brand-soft)] text-[var(--brand-text)]"
				>
					<Loader2 class="h-5 w-5 animate-spin" />
				</div>
				<div class="min-w-0">
					<p class="text-sm font-semibold text-[var(--text)]">Validando seu documento</p>
					{#if displayFileName}
						<p class="truncate text-xs text-[var(--text-muted)]">{displayFileName}</p>
					{/if}
				</div>
			</div>

			<ol class="space-y-2.5">
				{#each stageSteps as step}
					{@const active = stage === step.id}
					{@const completed = isStageDone(step.id)}
					<li class="flex items-center gap-2.5 text-sm">
						{#if completed}
							<CheckCircle2 class="h-4 w-4 shrink-0 text-[var(--success)]" />
							<span class="text-[var(--text)]">{step.label}</span>
						{:else if active}
							<Loader2 class="h-4 w-4 shrink-0 animate-spin text-[var(--brand-text)]" />
							<span class="font-medium text-[var(--text)]">{step.label}...</span>
						{:else}
							<span
								class="h-4 w-4 shrink-0 rounded-full border border-[var(--border)] bg-[var(--surface)]"
								aria-hidden="true"
							></span>
							<span class="text-[var(--text-muted)]">{step.label}</span>
						{/if}
					</li>
				{/each}
			</ol>
		</div>
	{/if}

	{#if errorMessage && !isBusy}
		<div
			class="flex items-start gap-3 rounded-[var(--radius-md)] border border-[var(--danger)]/30 bg-[var(--danger-soft)]/50 p-4"
			role="alert"
		>
			<XCircle class="mt-0.5 h-5 w-5 shrink-0 text-[var(--danger)]" />
			<div class="space-y-1 text-sm">
				<p class="font-semibold text-[var(--danger)]">Falha no envio ou na validação</p>
				<p class="text-[var(--text)]">{errorMessage}</p>
			</div>
		</div>
	{/if}

	{#if validationResult && normalizedVerdict && !isBusy}
		{@const meta = verdictMeta(normalizedVerdict)}
		<div class="rounded-[var(--radius-lg)] border p-5 {meta.boxClasses}">
			<div class="flex flex-wrap items-start justify-between gap-3">
				<div class="flex items-start gap-3 min-w-0">
					{#if normalizedVerdict === 'Approved'}
						<ShieldCheck class="mt-0.5 h-5 w-5 shrink-0 text-[var(--success)]" />
					{:else if normalizedVerdict === 'NeedsReview'}
						<AlertTriangle class="mt-0.5 h-5 w-5 shrink-0 text-[var(--warning)]" />
					{:else}
						<XCircle class="mt-0.5 h-5 w-5 shrink-0 text-[var(--danger)]" />
					{/if}
					<div class="min-w-0 space-y-1">
						<div class="flex flex-wrap items-center gap-2">
							<p class="text-sm font-semibold text-[var(--text)]">{meta.title}</p>
							<Badge variant={meta.badgeVariant}>{meta.label}</Badge>
						</div>
						<p class="text-xs text-[var(--text-muted)]">{meta.subtitle}</p>
					</div>
				</div>

				<Button variant="secondary" size="sm" onclick={handleReplace}>
					<RefreshCw class="h-3.5 w-3.5" />
					Trocar arquivo
				</Button>
			</div>

			<div
				class="mt-4 grid gap-3 rounded-[var(--radius-md)] border border-[var(--border)] bg-[var(--surface)] p-3.5 sm:grid-cols-2"
			>
				<div class="flex items-center gap-2 min-w-0">
					<FileText class="h-4 w-4 shrink-0 text-[var(--text-muted)]" />
					<div class="min-w-0">
						<p class="text-[11px] uppercase tracking-wide text-[var(--text-muted)]">Arquivo</p>
						<p class="truncate text-xs font-medium text-[var(--text)]">
							{displayFileName ?? fileKey ?? 'Documento enviado'}
						</p>
					</div>
				</div>

				<div class="min-w-0">
					<p class="text-[11px] uppercase tracking-wide text-[var(--text-muted)]">
						Tipo identificado
					</p>
					<p class="truncate text-xs font-medium text-[var(--text)]">
						{validationResult.documentType || 'Documento societário'}
					</p>
				</div>
			</div>

			{#if validationResult.summary}
				<div class="mt-3 space-y-1">
					<p class="text-xs font-semibold text-[var(--text)]">Resumo da análise</p>
					<p class="text-xs leading-relaxed text-[var(--text-muted)]">
						{validationResult.summary}
					</p>
				</div>
			{/if}

			{#if validationResult.reasons && validationResult.reasons.length > 0}
				<div class="mt-3 space-y-1.5">
					<p class="text-xs font-semibold text-[var(--text)]">Pontos observados</p>
					<ul class="space-y-1 text-xs text-[var(--text-muted)]">
						{#each validationResult.reasons as reason}
							<li class="flex items-start gap-2">
								<span
									class="mt-1.5 h-1.5 w-1.5 shrink-0 rounded-full bg-current opacity-70"
									aria-hidden="true"
								></span>
								<span>{reason}</span>
							</li>
						{/each}
					</ul>
				</div>
			{/if}

			{#if normalizedVerdict === 'NeedsReview'}
				<div
					class="mt-4 rounded-[var(--radius-sm)] border border-[var(--warning)]/30 bg-[var(--surface)] px-3.5 py-2.5 text-xs text-[var(--text)]"
				>
					<strong>Aviso:</strong> sua solicitação seguirá para a confirmação normalmente e nossa equipe
					poderá concluir a revisão do documento após a abertura.
				</div>
			{/if}
		</div>
	{/if}
</div>
