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
	class="mx-auto flex w-full flex-col items-center justify-center text-center {compact
		? 'max-w-sm px-4 py-8'
		: 'min-h-[calc(100vh-11rem)] max-w-xl px-4 py-6'} {className}"
>
	{#if imageSrc}
		<div
			class="relative w-full {compact
				? 'mb-7 max-w-[260px]'
				: 'mb-11 max-w-[440px]'}"
		>
			<div
				class="overflow-hidden rounded-3xl bg-[#fafafa] dark:bg-[#171717] dark:ring-1 dark:ring-[#262626] {compact
					? 'aspect-[4/3]'
					: 'aspect-[4/3]'}"
			>
				<img
					src={imageSrc}
					alt={imageAlt}
					class="h-full w-full object-contain {compact ? 'p-4' : 'p-6'} dark:brightness-95"
					loading="lazy"
				/>
			</div>

			{#if actions}
				<div
					class="absolute right-5 bottom-0 z-10 flex translate-y-1/2 items-center gap-2.5"
				>
					{@render actions()}
				</div>
			{/if}
		</div>
	{:else if icon}
		<div
			class="mb-5 flex items-center justify-center rounded-2xl bg-[var(--surface-muted)] text-[var(--text-muted)] {compact
				? 'h-12 w-12'
				: 'h-16 w-16'}"
			aria-hidden="true"
		>
			<Icon {icon} class={compact ? 'h-6 w-6' : 'h-8 w-8'} />
		</div>
	{/if}

	<h2
		class="text-balance font-bold tracking-tight text-[var(--text)] {compact
			? 'text-base'
			: 'text-2xl sm:text-[28px]'}"
	>
		{title}
	</h2>

	{#if description}
		<p
			class="mt-2 max-w-sm text-balance leading-relaxed text-[var(--text-muted)] {compact
				? 'text-xs'
				: 'text-sm sm:text-[15px]'}"
		>
			{description}
		</p>
	{/if}

	{#if actions && !imageSrc}
		<div class="mt-6 flex flex-wrap items-center justify-center gap-3">
			{@render actions()}
		</div>
	{/if}
</div>
