import { useEffect, useRef } from 'react';
import { useLocation } from 'react-router-dom';
import './portfolioMotion.css';

const targets = '.public-heading, .page-title, .about-section__body, .public-card, .public-timeline__entry, .skill-groups > section, .contact-columns, .project-detail__content > section, .project-detail .public-grid > img';

/** Animate only visible public content; content never depends on animation to appear. */
export function usePortfolioMotion() {
  const root = useRef<HTMLElement>(null);
  const { pathname } = useLocation();
  useEffect(() => {
    const element = root.current;
    if (!element || !window.matchMedia || !('IntersectionObserver' in window)) return;
    const preference = window.matchMedia('(prefers-reduced-motion: reduce)');
    const touch = window.matchMedia('(pointer: coarse)').matches;
    // Avoid promoting large sections (forms and skill grids) to mobile compositing layers.
    const selector = touch ? '.public-heading, .public-card, .public-timeline__entry' : targets;
    const seen = new WeakSet<Element>();
    const animations = new Set<Animation>();
    const cancel = () => { animations.forEach(animation => animation.cancel()); animations.clear(); };
    const observer = new IntersectionObserver(entries => {
      entries.forEach(entry => {
        if (!entry.isIntersecting) return;
        observer.unobserve(entry.target);
        entry.target.setAttribute('data-revealed', 'true');
        if (preference.matches || !(entry.target instanceof HTMLElement) || !entry.target.animate) return;
        if (touch && animations.size >= 2) return;
        const siblings = touch ? [] : Array.from(entry.target.parentElement?.children ?? []);
        const stagger = !touch && entry.target.matches('.public-card, .skill-groups > section')
          ? Math.min(siblings.indexOf(entry.target) % 4, 3) * 65 : 0;
        const animation = entry.target.animate(
          touch ? [{ opacity: 0.25 }, { opacity: 1 }]
            : entry.target.matches('img') ? [{ opacity: 0.25, scale: '0.98' }, { opacity: 1, scale: '1' }]
            : [{ opacity: 0.25, translate: '0 18px' }, { opacity: 1, translate: '0 0' }],
          { duration: touch ? 250 : 550, delay: stagger, easing: 'cubic-bezier(.22,1,.36,1)', fill: 'backwards' },
        );
        animations.add(animation);
        animation.onfinish = () => { animations.delete(animation); animation.cancel(); };
      });
    }, { threshold: 0.08 });
    const observe = (target: Element) => {
      if (!seen.has(target)) { seen.add(target); observer.observe(target); }
    };
    const discover = (node: Element) => {
      if (node.matches(selector)) observe(node);
      node.querySelectorAll(selector).forEach(observe);
    };
    // Inspect only newly inserted subtrees, not all existing portfolio content.
    const mutations = new MutationObserver(records => records.forEach(record => {
      record.addedNodes.forEach(node => { if (node instanceof Element) discover(node); });
    }));
    mutations.observe(element, { childList: true, subtree: true });
    discover(element);
    preference.addEventListener('change', cancel);
    window.addEventListener('beforeprint', cancel);
    return () => {
      observer.disconnect(); mutations.disconnect(); cancel();
      preference.removeEventListener('change', cancel);
      window.removeEventListener('beforeprint', cancel);
    };
  }, [pathname]);
  return root;
}
