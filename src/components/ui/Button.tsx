import type { ButtonHTMLAttributes, PropsWithChildren } from 'react';
import { Link } from 'react-router-dom';
import './ui.css';
type Props = PropsWithChildren<ButtonHTMLAttributes<HTMLButtonElement> & { variant?: 'primary' | 'secondary'; to?: string }>;
export function Button({ children, variant = 'primary', to, className = '', ...props }: Props) { const classes = `button button--${variant} ${className}`; return to ? <Link className={classes} to={to}>{children}</Link> : <button className={classes} {...props}>{children}</button>; }
