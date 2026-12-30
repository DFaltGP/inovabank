<script lang="ts">
	import Icon from '@iconify/svelte';

	export interface StepItem {
		label: string;
		description?: string;
	}

	interface Props {
		steps: StepItem[];
		currentStep: number;
		class?: string;
	}

	let { steps, currentStep, class: className = '' }: Props = $props();
</script>

<nav aria-label="Etapas do processo" class={className}>
	<ol class="flex flex-col gap-3 sm:flex-row sm:items-center sm:gap-2">
		{#each steps as step, index}
			<li class="flex flex-1 items-center gap-2.5" aria-current={index === currentStep ? 'step' : undefined}>
				<div class="flex min-w-0 items-center gap-2.5">
					<span
						class="flex h-7 w-7 shrink-0 items-center justify-center rounded-full text-xs font-semibold transition-colors {index < currentStep
							? 'bg-[var(--brand)] text-[var(--brand-contrast)]'
							: index === currentStep
								? 'border-2 border-[var(--brand)] bg-[var(--brand-soft)] text-[var(--brand-text)]'
								: 'border border-[var(--border)] bg-[var(--surface-muted)] text-[var(--text-muted)]'}"
					>
						{#if index < currentStep}
							<Icon icon="solar:check-read-linear" class="h-4 w-4" />
						{:else}
							{index + 1}
						{/if}
					</span>
					<div class="min-w-0">
						<p
							class="truncate text-sm font-medium {index === currentStep
								? 'text-[var(--text)]'
								: index < currentStep
									? 'text-[var(--brand-text)]'
									: 'text-[var(--text-muted)]'}"
						>
							{step.label}
						</p>
						{#if step.description}
							<p class="truncate text-xs text-[var(--text-muted)]">{step.description}</p>
						{/if}
					</div>
				</div>

				{#if index < steps.length - 1}
					<div
						class="hidden h-px flex-1 sm:block {index < currentStep
							? 'bg-[var(--brand)]'
							: 'bg-[var(--border)]'}"
						aria-hidden="true"
					></div>
				{/if}
			</li>
		{/each}
	</ol>
</nav>
