import { Menu, X } from 'lucide-react';
import { useState } from 'react';
import { Link, NavLink } from 'react-router-dom';
import './layout.css';
const links = [{ to: '/', label: 'Home' }, { to: '/projects', label: 'Projects' }, { to: '/achievements', label: 'Achievements' }, { to: '/resume', label: 'Résumé' }];
export function Navigation() { const [open, setOpen] = useState(false); return <header className="nav"><nav className="container nav__inner" aria-label="Primary"><Link className="brand" to="/">ME10X</Link><button className="nav__toggle" aria-expanded={open} aria-controls="main-menu" onClick={() => setOpen(!open)}>{open ? <X /> : <Menu />}<span className="sr-only">Menu</span></button><div id="main-menu" className={`nav__links ${open ? 'is-open' : ''}`}>{links.map((link) => <NavLink key={link.to} to={link.to} onClick={() => setOpen(false)}>{link.label}</NavLink>)}<a href="/#contact" onClick={()=>setOpen(false)}>Contact</a></div></nav></header>; }
