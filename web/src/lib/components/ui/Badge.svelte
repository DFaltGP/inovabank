<script lang="ts">
	import type { Snippet } from 'svelte';
	import type { HTMLAttributes } from 'svelte/elements';

	type Variant = 'success' | 'warning' | 'danger' | 'neutral' | 'brand';

	interface Props extends HTMLAttributes<HTMLSpanElement> {
		variant?: Variant;
		children: Snippet;
	}

	let {
		variant = 'neutral',
		class: className = '',
		children,
		...rest
	}: Props = $props();

	const variantClasses: Record<Variant, string> = {
		success: 'bg-[var(--success-soft)] text-[var(--success)] border-transparent',
		warning: 'bg-[var(--warning-soft)] text-[var(--warning)] border-transparent',
		danger: 'bg-[var(--danger-soft)] text-[var(--danger)] border-transparent',
		neutral: 'bg-[var(--surface-muted)] text-[var(--text-muted)] border-[var(--border)]',
		brand: 'bg-[var(--brand-soft)] text-[var(--brand-text)] border-transparent'
	};
</script>

<span
	class="inline-flex items-center gap-1 rounded-full border px-2.5 py-0.5 text-xs font-medium whitespace-nowrap {variantClasses[variant]} {className}"
	{...rest}
>
	{@render children()}
</span>
