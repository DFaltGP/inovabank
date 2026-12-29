<script lang="ts">
	import { Check } from 'lucide-svelte';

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
			{@const isCompleted = index < currentStep}
			{@const isCurrent = index === currentStep}

			<li class="flex flex-1 items-center gap-2.5" aria-current={isCurrent ? 'step' : undefined}>
				<div class="flex items-center gap-2.5 min-w-0">
					<span
						class="flex h-7 w-7 shrink-0 items-center justify-center rounded-full text-xs font-semibold transition-colors {isCompleted
							? 'bg-[var(--brand)] text-[var(--brand-contrast)]'
							: isCurrent
								? 'border-2 border-[var(--brand)] bg-[var(--brand-soft)] text-[var(--brand-text)]'
								: 'border border-[var(--border)] bg-[var(--surface-muted)] text-[var(--text-muted)]'}"
					>
						{#if isCompleted}
							<Check class="h-3.5 w-3.5" strokeWidth={2.75} />
						{:else}
							{index + 1}
						{/if}
					</span>
					<div class="min-w-0">
						<p
							class="truncate text-sm font-medium {isCurrent
								? 'text-[var(--text)]'
								: isCompleted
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
						class="hidden h-px flex-1 sm:block {isCompleted
							? 'bg-[var(--brand)]'
							: 'bg-[var(--border)]'}"
						aria-hidden="true"
					></div>
				{/if}
			</li>
		{/each}
	</ol>
</nav>
