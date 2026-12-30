<script lang="ts">
	import '../app.css';
	import type { Snippet } from 'svelte';
	import { onMount } from 'svelte';
	import { page } from '$app/state';
	import Icon from '@iconify/svelte';
	import { accountStore } from '$lib/state/account.svelte';
	import { normalizeAccountStatus } from '$lib/types/api';

	interface Props {
		children: Snippet;
	}

	let { children }: Props = $props();
	let mobileMenuOpen = $state(false);

	const navItems = [
		{ href: '/', label: 'Início', icon: 'solar:home-2-linear' },
		{ href: '/onboarding', label: 'Abrir conta', icon: 'solar:user-plus-linear' },
		{ href: '/statement', label: 'Extrato', icon: 'solar:document-text-linear' },
		{ href: '/transactions', label: 'Movimentações', icon: 'solar:transfer-horizontal-linear' },
		{ href: '/settings', label: 'Configurações', icon: 'solar:settings-linear' }
	] as const;

	onMount(() => {
		accountStore.init();
	});

	function isActive(href: string): boolean {
		const pathname = page.url.pathname;
		if (href === '/') return pathname === '/';
		return pathname === href || pathname.startsWith(`${href}/`);
	}

	function formatShortId(id: string): string {
		return id.length > 10 ? `${id.slice(0, 8)}…` : id;
	}

	const accountStatus = $derived(
		accountStore.account ? normalizeAccountStatus(accountStore.account.status) : null
	);

	const currentPageTitle = $derived.by(() => {
		const pathname = page.url.pathname;
		if (pathname === '/') return 'Início';
		const match = navItems.find(
			(item) => item.href !== '/' && (pathname === item.href || pathname.startsWith(`${item.href}/`))
		);
		return match?.label ?? '';
	});

	function closeMobileMenu(): void {
		mobileMenuOpen = false;
	}
</script>

<div class="min-h-screen bg-[var(--bg)] text-[var(--text)]">
	{#if mobileMenuOpen}
		<button
			type="button"
			class="fixed inset-0 z-40 bg-black/60 lg:hidden"
			aria-label="Fechar menu"
			onclick={closeMobileMenu}
		></button>
	{/if}

	<!-- Sidebar -->
	<aside
		class="fixed inset-y-0 left-0 z-50 flex w-60 flex-col border-r border-[var(--graphite-800)] bg-[var(--graphite-950)] text-neutral-100 transition-transform duration-200 lg:translate-x-0 {mobileMenuOpen
			? 'translate-x-0'
			: '-translate-x-full'}"
	>
		<div class="flex h-16 items-center justify-between border-b border-[var(--graphite-800)] px-5">
			<a href="/" class="flex items-center gap-2.5" onclick={closeMobileMenu}>
				<span
					class="flex h-7 w-7 items-center justify-center rounded-md bg-[var(--brand)] text-xs font-bold text-[var(--brand-contrast)]"
					aria-hidden="true"
				>
					IB
				</span>
				<span class="text-sm font-semibold tracking-tight text-white">InovaBank</span>
			</a>

			<button
				type="button"
				class="rounded-md p-1.5 text-neutral-400 hover:bg-[var(--graphite-800)] hover:text-white lg:hidden"
				aria-label="Fechar menu"
				onclick={closeMobileMenu}
			>
				<Icon icon="solar:close-circle-linear" class="h-5 w-5" />
			</button>
		</div>

		<nav aria-label="Navegação principal" class="flex-1 overflow-y-auto px-3 py-5">
			<ul class="flex flex-col gap-1">
				{#each navItems as item}
					<li>
						<a
							href={item.href}
							onclick={closeMobileMenu}
							aria-current={isActive(item.href) ? 'page' : undefined}
							class="flex items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-medium transition-colors {isActive(item.href)
								? 'bg-[var(--graphite-900)] text-white'
								: 'text-neutral-400 hover:bg-[var(--graphite-900)]/60 hover:text-neutral-100'}"
						>
							<Icon
								icon={item.icon}
								class="h-[18px] w-[18px] shrink-0 {isActive(item.href)
									? 'text-[var(--brand)]'
									: 'text-neutral-500'}"
							/>
							<span>{item.label}</span>
						</a>
					</li>
				{/each}
			</ul>
		</nav>

		<div class="border-t border-[var(--graphite-800)] p-4">
			{#if accountStore.account}
				<div class="rounded-lg bg-[var(--graphite-900)] px-3 py-2.5">
					<p class="truncate text-xs font-medium text-neutral-100">
						{accountStore.account.razaoSocial}
					</p>
					<p class="truncate text-[11px] text-neutral-400">
						Ag. {accountStore.account.agencia}
					</p>
				</div>
			{:else if accountStore.accountId}
				<div class="rounded-lg bg-[var(--graphite-900)] px-3 py-2.5">
					<p class="text-[11px] text-neutral-400">Conta conectada</p>
					<p class="truncate text-xs font-medium text-neutral-100">
						{formatShortId(accountStore.accountId)}
					</p>
				</div>
			{:else}
				<a
					href="/onboarding"
					onclick={closeMobileMenu}
					class="block rounded-lg border border-[var(--graphite-800)] bg-[var(--graphite-900)] px-3 py-2.5 text-center text-xs font-medium text-neutral-200 transition-colors hover:border-[var(--brand)] hover:text-white"
				>
					Abrir conta
				</a>
			{/if}
		</div>
	</aside>

	<!-- Main column -->
	<div class="flex min-h-screen flex-col lg:pl-60">
		<header
			class="sticky top-0 z-30 flex h-16 items-center justify-between gap-4 border-b border-[var(--border)] bg-[var(--surface)] px-4 sm:px-6 lg:px-10"
		>
			<div class="flex min-w-0 items-center gap-3">
				<button
					type="button"
					class="inline-flex h-9 w-9 items-center justify-center rounded-lg border border-[var(--border)] text-[var(--text)] hover:bg-[var(--surface-muted)] lg:hidden"
					aria-label="Abrir menu"
					onclick={() => (mobileMenuOpen = true)}
				>
					<Icon icon="solar:hamburger-menu-linear" class="h-5 w-5" />
				</button>

				{#if accountStore.account}
					<div class="flex min-w-0 items-center gap-2.5">
						<span class="truncate text-sm font-medium text-[var(--text)]">
							{accountStore.account.razaoSocial}
						</span>
						{#if accountStatus && accountStatus !== 'Ativa'}
							<span class="text-xs font-medium text-[var(--warning)]">{accountStatus}</span>
						{/if}
					</div>
				{:else}
					<span class="text-sm text-[var(--text-muted)]">InovaBank Empresas</span>
				{/if}
			</div>

			<div class="flex shrink-0 items-center gap-2">
				<button
					type="button"
					onclick={() => accountStore.toggleHideBalance()}
					aria-label={accountStore.hideBalance ? 'Mostrar saldo' : 'Ocultar saldo'}
					title={accountStore.hideBalance ? 'Mostrar saldo' : 'Ocultar saldo'}
					class="inline-flex h-9 w-9 items-center justify-center rounded-lg border border-[var(--border)] text-[var(--text-muted)] transition-colors hover:bg-[var(--surface-muted)] hover:text-[var(--text)] cursor-pointer"
				>
					<Icon
						icon={accountStore.hideBalance ? 'solar:eye-linear' : 'solar:eye-closed-linear'}
						class="h-[18px] w-[18px]"
					/>
				</button>

				<button
					type="button"
					onclick={() => accountStore.toggleTheme()}
					aria-label={accountStore.theme === 'dark' ? 'Tema claro' : 'Tema escuro'}
					title={accountStore.theme === 'dark' ? 'Tema claro' : 'Tema escuro'}
					class="inline-flex h-9 w-9 items-center justify-center rounded-lg border border-[var(--border)] text-[var(--text-muted)] transition-colors hover:bg-[var(--surface-muted)] hover:text-[var(--text)] cursor-pointer"
				>
					<Icon
						icon={accountStore.theme === 'dark' ? 'solar:sun-linear' : 'solar:moon-linear'}
						class="h-[18px] w-[18px]"
					/>
				</button>
			</div>
		</header>

		<main class="relative flex-1 p-6 sm:p-8">
			{#if currentPageTitle}
				<h1
					class="mb-6 text-right text-sm font-medium tracking-tight text-[var(--text-muted)]"
				>
					{currentPageTitle}
				</h1>
			{/if}
			<div class="mx-auto w-full max-w-5xl">
				{@render children()}
			</div>
		</main>
	</div>
</div>