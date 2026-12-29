<script lang="ts">
	import type { HTMLInputAttributes } from 'svelte/elements';

	interface Props extends HTMLInputAttributes {
		label?: string;
		helperText?: string;
		error?: string | null;
		value?: string | number;
	}

	let {
		label,
		helperText,
		error = null,
		id,
		value = $bindable(''),
		class: className = '',
		...rest
	}: Props = $props();

	const fallbackId = `input-${Math.random().toString(36).slice(2, 9)}`;
	const inputId = $derived(id ?? fallbackId);
	const describedBy = $derived(
		error ? `${inputId}-error` : helperText ? `${inputId}-helper` : undefined
	);
</script>

<div class="flex flex-col gap-1.5">
	{#if label}
		<label for={inputId} class="text-sm font-medium text-[var(--text)]">
			{label}
		</label>
	{/if}

	<input
		id={inputId}
		bind:value
		aria-invalid={error ? 'true' : undefined}
		aria-describedby={describedBy}
		class="h-10 w-full rounded-[var(--radius-sm)] border bg-[var(--surface)] px-3 text-sm text-[var(--text)] placeholder:text-[var(--text-muted)]/70 transition-colors focus:outline-none focus:ring-2 focus:ring-offset-0 disabled:cursor-not-allowed disabled:opacity-60 {error
			? 'border-[var(--danger)] focus:border-[var(--danger)] focus:ring-[var(--danger)]/30'
			: 'border-[var(--border)] focus:border-[var(--brand-text)] focus:ring-[var(--brand)]/40'} {className}"
		{...rest}
	/>

	{#if error}
		<p id="{inputId}-error" class="text-xs font-medium text-[var(--danger)]" role="alert">
			{error}
		</p>
	{:else if helperText}
		<p id="{inputId}-helper" class="text-xs text-[var(--text-muted)]">
			{helperText}
		</p>
	{/if}
</div>
