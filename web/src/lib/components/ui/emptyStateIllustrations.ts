export type EmptyStateIllustrationId =
	| 'empty-account'
	| 'empty-statement'
	| 'empty-search'
	| 'empty-settings';

export interface ThemeIllustrationVariant {
	src: string;
	className: string;
}

export interface EmptyStateIllustrationRule {
	id: EmptyStateIllustrationId;
	light: ThemeIllustrationVariant;
	dark: ThemeIllustrationVariant;
}

/**
 * Explicit theme illustration rules per ID/filename using pure static SVG images.
 * Never uses global color/luminance inversion (`filter: invert`) or animations.
 */
export const EMPTY_STATE_ILLUSTRATIONS: Record<
	EmptyStateIllustrationId,
	EmptyStateIllustrationRule
> = {
	'empty-account': {
		id: 'empty-account',
		light: {
			src: '/images/empty-account.svg',
			className: ''
		},
		dark: {
			src: '/images/empty-account-dark.svg',
			className: ''
		}
	},
	'empty-statement': {
		id: 'empty-statement',
		light: {
			src: '/images/empty-statement.svg',
			className: ''
		},
		dark: {
			src: '/images/empty-statement-dark.svg',
			className: ''
		}
	},
	'empty-search': {
		id: 'empty-search',
		light: {
			src: '/images/empty-search.svg',
			className: ''
		},
		dark: {
			src: '/images/empty-search-dark.svg',
			className: ''
		}
	},
	'empty-settings': {
		id: 'empty-settings',
		light: {
			src: '/images/empty-settings.svg',
			className: ''
		},
		dark: {
			src: '/images/empty-settings-dark.svg',
			className: ''
		}
	}
};

export function extractIllustrationId(src?: string): EmptyStateIllustrationId | null {
	if (!src) return null;
	const filename = src.split('/').pop() ?? '';
	const stem = filename
		.replace(/\.[^.]+$/, '')
		.replace(/-(?:dark|light)$/, '');

	if (stem in EMPTY_STATE_ILLUSTRATIONS) {
		return stem as EmptyStateIllustrationId;
	}
	return null;
}

export function resolveEmptyStateIllustration(
	illustrationId?: EmptyStateIllustrationId,
	imageSrc?: string,
	darkImageSrc?: string
): {
	id: EmptyStateIllustrationId | null;
	light: ThemeIllustrationVariant | null;
	dark: ThemeIllustrationVariant | null;
} {
	const id = illustrationId ?? extractIllustrationId(imageSrc);
	if (id) {
		const rule = EMPTY_STATE_ILLUSTRATIONS[id];
		return {
			id,
			light: rule.light,
			dark: darkImageSrc ? { ...rule.dark, src: darkImageSrc } : rule.dark
		};
	}

	if (!imageSrc) {
		return { id: null, light: null, dark: null };
	}

	return {
		id: null,
		light: {
			src: imageSrc,
			className: ''
		},
		dark: {
			src: darkImageSrc ?? imageSrc,
			className: ''
		}
	};
}
