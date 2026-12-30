<script lang="ts">
	import Icon from '@iconify/svelte';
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
	const MAX_FILE_SIZE_BYTES = 10 * 1024 * 1024;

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
		if (ALLOWED_MIME_TYPES.has(file.type)) return file.type;
		const lower = file.name.toLowerCase();
		if (lower.endsWith('.pdf')) return 'application/pdf';
		if (lower.endsWith('.png')) return 'image/png';
		return 'image/jpeg';
	}

	function validateFile(file: File): string | null {
		if (!ALLOWED_MIME_TYPES.has(file.type) && !ALLOWED_EXTENSIONS.test(file.name)) {
			return 'Envie um arquivo PDF, JPG ou PNG.';
		}
		if (file.size === 0) return 'O arquivo selecionado está vazio.';
		if (file.size > MAX_FILE_SIZE_BYTES) return 'O arquivo deve ter no máximo 10 MB.';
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
			errorMessage =
				err instanceof ApiError
					? err.message
					: 'Não foi possível enviar o documento. Tente novamente.';
		}
	}

	function handleFileChange(event: Event): void {
		const input = event.currentTarget as HTMLInputElement;
		const file = input.files?.[0];
		if (file) void processFile(file);
		input.value = '';
	}

	function handleDrop(event: DragEvent): void {
		event.preventDefault();
		isDragging = false;
		if (isBusy) return;
		const file = event.dataTransfer?.files?.[0];
		if (file) void processFile(file);
	}

	function handleReplace(): void {
		stage = 'idle';
		errorMessage = null;
		selectedFileName = null;
		onReset();
	}

	const stageLabels: Record<Stage, string> = {
		idle: '',
		requesting_url: 'Preparando envio...',
		uploading: 'Enviando arquivo...',
		validating: 'Conferindo dados...',
		done: '',
		error: ''
	};

	function verdictMeta(verdict: KycVerdict): {
		label: string;
		variant: 'success' | 'warning' | 'danger';
		title: string;
		subtitle: string;
	} {
		if (verdict === 'Approved') {
			return {
				label: 'Aprovado',
				variant: 'success',
				title: 'Documento conferido',
				subtitle: 'Os dados conferem com a empresa.'
			};
		}
		if (verdict === 'NeedsReview') {
			return {
				label: 'Em revisão',
				variant: 'warning',
				title: 'Documento em revisão',
				subtitle: 'Você pode continuar ou enviar um arquivo mais nítido.'
			};
		}
		return {
			label: 'Recusado',
			variant: 'danger',
			title: 'Documento recusado',
			subtitle: 'Verifique os pontos abaixo e envie outro arquivo.'
		};
	}
</script>

<div class="flex flex-col gap-4">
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
			ondragover={(e) => {
				e.preventDefault();
				isDragging = true;
			}}
			ondragleave={() => (isDragging = false)}
			ondrop={handleDrop}
			onclick={() => fileInputEl?.click()}
			onkeydown={(e) => {
				if (e.key === 'Enter' || e.key === ' ') {
					e.preventDefault();
					fileInputEl?.click();
				}
			}}
			class="flex flex-col items-center justify-center gap-3 rounded-xl border border-dashed px-6 py-12 text-center transition-colors cursor-pointer {isDragging
				? 'border-[var(--brand)] bg-[var(--brand-soft)]'
				: 'border-[var(--border)] bg-[var(--surface-muted)]/40 hover:border-[var(--text)]/40'}"
		>
			<Icon icon="solar:cloud-upload-linear" class="h-7 w-7 text-[var(--text-muted)]" />
			<div class="space-y-1">
				<p class="text-sm font-medium text-[var(--text)]">
					Arraste o arquivo ou clique para escolher
				</p>
				<p class="text-xs text-[var(--text-muted)]">PDF, JPG ou PNG (máx. 10 MB)</p>
			</div>
		</div>
	{/if}

	{#if isBusy}
		<div
			class="flex items-center gap-3 rounded-xl border border-[var(--border)] bg-[var(--surface-muted)]/40 px-5 py-6"
			role="status"
			aria-live="polite"
		>
			<Icon icon="solar:refresh-linear" class="h-5 w-5 animate-spin text-[var(--brand-text)]" />
			<div class="min-w-0">
				<p class="text-sm font-medium text-[var(--text)]">{stageLabels[stage]}</p>
				{#if displayFileName}
					<p class="truncate text-xs text-[var(--text-muted)]">{displayFileName}</p>
				{/if}
			</div>
		</div>
	{/if}

	{#if errorMessage && !isBusy}
		<p
			class="rounded-lg border border-[var(--danger)]/30 bg-[var(--danger-soft)] px-4 py-3 text-sm text-[var(--danger)]"
			role="alert"
		>
			{errorMessage}
		</p>
	{/if}

	{#if validationResult && normalizedVerdict && !isBusy}
		<div class="rounded-xl border border-[var(--border)] bg-[var(--surface-muted)]/30 p-5">
			<div class="flex flex-wrap items-start justify-between gap-3">
				<div class="space-y-1">
					<div class="flex items-center gap-2">
						<p class="text-sm font-semibold text-[var(--text)]">
							{verdictMeta(normalizedVerdict).title}
						</p>
						<Badge variant={verdictMeta(normalizedVerdict).variant}>
							{verdictMeta(normalizedVerdict).label}
						</Badge>
					</div>
					<p class="text-xs text-[var(--text-muted)]">
						{verdictMeta(normalizedVerdict).subtitle}
					</p>
				</div>

				<Button variant="secondary" size="sm" onclick={handleReplace}>
					Trocar arquivo
				</Button>
			</div>

			{#if displayFileName || fileKey}
				<p class="mt-3 truncate text-xs text-[var(--text-muted)]">
					{displayFileName ?? fileKey}
				</p>
			{/if}

			{#if validationResult.reasons && validationResult.reasons.length > 0}
				<ul class="mt-3 space-y-1 text-xs text-[var(--text-muted)]">
					{#each validationResult.reasons as reason}
						<li>• {reason}</li>
					{/each}
				</ul>
			{/if}
		</div>
	{/if}
</div>
