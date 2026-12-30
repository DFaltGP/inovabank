<script lang="ts">
	import type { Snippet } from 'svelte';
	import Icon from '@iconify/svelte';

	interface Props {
		title: string;
		description?: string;
		icon?: string;
		imageSrc?: string;
		darkImageSrc?: string;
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
		darkImageSrc,
		imageAlt = '',
		compact = false,
		actions,
		class: className = ''
	}: Props = $props();

	const resolvedDarkSrc = $derived(
		darkImageSrc ?? (imageSrc ? imageSrc.replace(/(\.[^.]+)$/, '-dark$1') : undefined)
	);
</script>

{#if compact}
	<div class="mx-auto flex w-full max-w-sm flex-col items-center justify-center px-4 py-10 text-center {className}">
		{#if imageSrc}
			<div class="mb-4 flex aspect-[16/10] w-full max-w-[240px] items-center justify-center">
				<img
					src={imageSrc}
					alt={imageAlt}
					class="h-full w-full object-contain mix-blend-multiply brightness-[1.04] contrast-[1.04] dark:hidden"
					loading="lazy"
				/>
				{#if resolvedDarkSrc}
					<img
						src={resolvedDarkSrc}
						alt={imageAlt}
						class="hidden h-full w-full object-contain mix-blend-lighten dark:block"
						loading="lazy"
					/>
				{/if}
			</div>
		{:else if icon}
			<div
				class="mb-4 flex h-12 w-12 items-center justify-center rounded-2xl bg-[var(--surface-muted)] text-[var(--text-muted)]"
				aria-hidden="true"
			>
				<Icon {icon} class="h-6 w-6" />
			</div>
		{/if}

		<h2 class="text-sm font-semibold tracking-tight text-[var(--text)]">{title}</h2>
		{#if description}
			<p class="mt-1 text-xs leading-relaxed text-[var(--text-muted)]">{description}</p>
		{/if}
		{#if actions}
			<div class="mt-4 flex flex-wrap items-center justify-center gap-2">
				{@render actions()}
			</div>
		{/if}
	</div>
{:else}
	<div
		class="mx-auto flex min-h-[calc(100vh-11rem)] w-full max-w-2xl flex-col items-center justify-center py-6 {className}"
	>
		{#if imageSrc}
			<div class="flex aspect-[16/10] w-full items-center justify-center">
				<img
					src={imageSrc}
					alt={imageAlt}
					class="h-full w-full object-contain mix-blend-multiply brightness-[1.04] contrast-[1.04] dark:hidden"
					loading="lazy"
				/>
				{#if resolvedDarkSrc}
					<img
						src={resolvedDarkSrc}
						alt={imageAlt}
						class="hidden h-full w-full object-contain mix-blend-lighten dark:block"
						loading="lazy"
					/>
				{/if}
			</div>
		{:else if icon}
			<div
				class="flex aspect-[16/10] w-full items-center justify-center text-[var(--text-muted)]"
				aria-hidden="true"
			>
				<Icon {icon} class="h-16 w-16" />
			</div>
		{/if}

		<div class="mt-6 flex w-full flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
			<div class="min-w-0 text-left">
				<h2 class="text-xl font-bold tracking-tight text-[var(--text)] sm:text-2xl">
					{title}
				</h2>
				{#if description}
					<p class="mt-1 text-sm leading-relaxed text-[var(--text-muted)]">
						{description}
					</p>
				{/if}
			</div>

			{#if actions}
				<div class="flex shrink-0 flex-wrap items-center gap-2.5 sm:justify-end">
					{@render actions()}
				</div>
			{/if}
		</div>
	</div>
{/if}
