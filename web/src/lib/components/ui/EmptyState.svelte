<script lang="ts">
	import type { Snippet } from 'svelte';
	import Icon from '@iconify/svelte';

	interface Props {
		title: string;
		description?: string;
		icon?: string;
		imageSrc?: string;
		imageAlt?: string;
		compact?: boolean;
		actions?: Snippet;
		class?: string;
	}

	let {
		title,
		description,
		icon,
		imageSrc,
		imageAlt = '',
		compact = false,
		actions,
		class: className = ''
	}: Props = $props();
</script>

<div
	class="mx-auto flex w-full max-w-md flex-col items-center justify-center text-center {compact
		? 'px-4 py-10'
		: 'px-6 py-20'} {className}"
>
	{#if imageSrc}
		<div
			class="mb-5 flex items-center justify-center overflow-hidden rounded-2xl bg-[#fafafa] p-1 dark:bg-[#171717] dark:ring-1 dark:ring-[#262626] {compact
				? 'h-24 w-24'
				: 'h-32 w-32'}"
		>
			<img
				src={imageSrc}
				alt={imageAlt}
				class="h-full w-full object-contain dark:brightness-95"
				loading="lazy"
			/>
		</div>
	{:else if icon}
		<div
			class="mb-4 flex items-center justify-center rounded-xl bg-[var(--surface-muted)] text-[var(--text-muted)] {compact
				? 'h-10 w-10'
				: 'h-12 w-12'}"
			aria-hidden="true"
		>
			<Icon {icon} class={compact ? 'h-5 w-5' : 'h-6 w-6'} />
		</div>
	{/if}

	<h2 class="text-balance font-semibold tracking-tight text-[var(--text)] {compact ? 'text-sm' : 'text-base'}">
		{title}
	</h2>

	{#if description}
		<p class="mt-1.5 max-w-sm text-balance text-sm leading-relaxed text-[var(--text-muted)]">
			{description}
		</p>
	{/if}

	{#if actions}
		<div class="mt-6 flex flex-wrap items-center justify-center gap-3">
			{@render actions()}
		</div>
	{/if}
</div>
