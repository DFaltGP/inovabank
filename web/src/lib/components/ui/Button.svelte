<script lang="ts">
	import type { Snippet } from 'svelte';
	import type { HTMLButtonAttributes } from 'svelte/elements';

	type Variant = 'primary' | 'secondary' | 'ghost' | 'danger';
	type Size = 'sm' | 'md' | 'lg';

	interface Props extends HTMLButtonAttributes {
		variant?: Variant;
		size?: Size;
		loading?: boolean;
		children: Snippet;
	}

	let {
		variant = 'primary',
		size = 'md',
		loading = false,
		disabled = false,
		type = 'button',
		class: className = '',
		children,
		...rest
	}: Props = $props();

	const variantClasses: Record<Variant, string> = {
		primary:
			'bg-[var(--brand)] text-[var(--brand-contrast)] hover:bg-[var(--brand-hover)] focus-visible:ring-[var(--brand)] font-semibold border border-transparent',
		secondary:
			'bg-[var(--surface)] text-[var(--text)] hover:bg-[var(--surface-muted)] focus-visible:ring-[var(--graphite-700)] font-medium border border-[var(--border)]',
		ghost:
			'bg-transparent text-[var(--text-muted)] hover:bg-[var(--surface-muted)] hover:text-[var(--text)] focus-visible:ring-[var(--graphite-700)] font-medium border border-transparent',
		danger:
			'bg-[var(--danger)] text-white hover:opacity-90 focus-visible:ring-[var(--danger)] font-semibold border border-transparent'
	};

	const sizeClasses: Record<Size, string> = {
		sm: 'h-8 px-3 text-xs rounded-[var(--radius-sm)] gap-1.5',
		md: 'h-10 px-4 text-sm rounded-[var(--radius-sm)] gap-2',
		lg: 'h-11 px-5 text-sm rounded-[var(--radius-md)] gap-2'
	};
</script>

<button
	{type}
	disabled={disabled || loading}
	class="inline-flex items-center justify-center whitespace-nowrap transition-colors cursor-pointer select-none focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] disabled:opacity-50 disabled:cursor-not-allowed {variantClasses[variant]} {sizeClasses[size]} {className}"
	{...rest}
>
	{#if loading}
		<span
			class="inline-block h-4 w-4 animate-spin rounded-full border-2 border-current border-t-transparent"
			aria-hidden="true"
		></span>
	{/if}
	{@render children()}
</button>
