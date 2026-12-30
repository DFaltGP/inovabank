<script lang="ts">
	import type { Snippet } from 'svelte';
	import type { HTMLAttributes } from 'svelte/elements';

	interface Props extends HTMLAttributes<HTMLDivElement> {
		padded?: boolean;
		children: Snippet;
	}

	let {
		padded = true,
		class: className = '',
		children,
		...rest
	}: Props = $props();
</script>

<div
	class="rounded-[var(--radius-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-card)] {padded ? 'p-5 sm:p-6' : ''} {className}"
	{...rest}
>
	{@render children()}
</div>
