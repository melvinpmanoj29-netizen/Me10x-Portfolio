import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { AcademicPerformance } from '../portfolio/AcademicPerformance';
import {
  createEducation, deleteEducation, educationItems, updateEducation,
  type ContentStatus, type Education,
} from './adminService';

const blank: Education = {
  id: '', qualification: '', institution: '', description: '', status: 'draft', displayOrder: 0,
  cgpa: null, cgpaScale: 10, cgpaSemester: null, showCgpa: false, showCgpaUpdatedDate: false,
};

export function EducationEditor() {
  const list = useQuery({ queryKey: ['admin-education'], queryFn: educationItems, retry: false });
  return <div>
    {list.isPending && <p role="status">Loading education…</p>}
    {list.isError && <p role="alert">Unable to load education.</p>}
    <ul className="cms-list">{list.data?.map(item => <li key={item.id}><EducationForm item={item}/></li>)}</ul>
    <EducationForm item={blank}/>
  </div>;
}

const decimal = /^\d+(?:\.\d{1,2})?$/;

function EducationForm({ item }: { item: Education }) {
  const client = useQueryClient();
  const [value, setValue] = useState(item);
  const [score, setScore] = useState(String(item.cgpa ?? ''));
  const [scale, setScale] = useState(String(item.cgpaScale ?? 10));
  const [semester, setSemester] = useState(String(item.cgpaSemester ?? ''));
  const error = !decimal.test(scale) || Number(scale) <= 0 || Number(scale) > 999999.99
    ? 'Enter a positive scale up to 999999.99 with at most two decimal places.'
    : score && (!decimal.test(score) || Number(score) > Number(scale))
      ? 'Enter a CGPA from zero to the grading scale with at most two decimal places.'
      : semester && (!/^\d+$/.test(semester) || Number(semester) < 1 || Number(semester) > 2147483647)
        ? 'Enter a positive whole semester number.' : '';
  const refresh = () => Promise.all([
    client.invalidateQueries({ queryKey: ['admin-education'] }),
    client.invalidateQueries({ queryKey: ['public', 'education'] }),
    client.invalidateQueries({ queryKey: ['resume-builder'] }),
  ]);
  const save = useMutation({
    mutationFn: async () => {
      const {id, ...fields} = value;
      const data = { ...fields, description: value.description || null, cgpa: score === '' ? null : Number(score),
        cgpaScale: Number(scale), cgpaSemester: semester ? Number(semester) : null };
      if (id) await updateEducation({ id, ...data });
      else await createEducation(data);
    },
    onSuccess: async () => {
      if (!item.id) {
        setValue(blank);
        setScore('');
        setScale('10');
        setSemester('');
      }
      await refresh();
    },
  });
  const remove = useMutation({ mutationFn: () => deleteEducation(item.id), onSuccess: refresh });
  function changeScore(next: string) {
    setScore(next);
    if (!next) {
      setSemester('');
      setValue({...value, showCgpa:false, showCgpaUpdatedDate:false});
    }
  }
  return <form className="contact-form" onSubmit={e=>{
    e.preventDefault();
    if (!error && value.qualification.trim() && value.institution.trim() && !save.isPending) save.mutate();
  }}>
    <label>Qualification<input value={value.qualification} maxLength={300} required onChange={e=>setValue({...value,qualification:e.target.value})}/></label>
    <label>Institution<input value={value.institution} maxLength={300} required onChange={e=>setValue({...value,institution:e.target.value})}/></label>
    <label>Description<textarea value={value.description ?? ''} maxLength={5000} onChange={e=>setValue({...value,description:e.target.value})}/></label>
    <label>Display order<input type="number" value={value.displayOrder} onChange={e=>setValue({...value,displayOrder:Number(e.target.value)})}/></label>
    <label>Publication<select value={value.status} onChange={e=>setValue({...value,status:e.target.value as ContentStatus})}>
      <option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option>
    </select></label>
    <fieldset className="education-grade">
      <legend>Academic performance</legend>
      <div>
        <label>Current CGPA (optional)<input inputMode="decimal" value={score} onChange={e=>changeScore(e.target.value)}/></label>
        <label>Grading scale<input inputMode="decimal" required value={scale} onChange={e=>setScale(e.target.value)}/></label>
      </div>
      <label>Calculated up to semester (optional)<input inputMode="numeric" disabled={!score} value={semester} onChange={e=>setSemester(e.target.value)}/></label>
      <label><input type="checkbox" disabled={!score} checked={value.showCgpa} onChange={e=>setValue({...value,showCgpa:e.target.checked})}/>Display CGPA publicly</label>
      <label><input type="checkbox" disabled={!score} checked={value.showCgpaUpdatedDate} onChange={e=>setValue({...value,showCgpaUpdatedDate:e.target.checked})}/>Show last updated date</label>
      {error && <p role="alert">{error}</p>}
      {score && !error && <div>
        <small>Live preview · {value.showCgpa && value.status==='published'?'Public on save':'Hidden from visitors'}</small>
        <AcademicPerformance score={Number(score)} scale={Number(scale)} semester={semester?Number(semester):null}
          updated={value.showCgpaUpdatedDate ? item.cgpaUpdatedAt : null}/>
      </div>}
      {score && <button type="button" onClick={()=>changeScore('')}>Remove CGPA</button>}
    </fieldset>
    <div className="education-actions">
      <button className="button button--primary" disabled={!!error || save.isPending || remove.isPending}>{item.id?'Save changes':'Add education'}</button>
      {item.id && <button type="button" disabled={remove.isPending || save.isPending} onClick={()=>{if(window.confirm('Delete this education entry?')) remove.mutate();}}>Delete</button>}
    </div>
    {save.isSuccess && <p role="status">Saved.</p>}
    {(save.isError || remove.isError) && <p role="alert">Unable to save education changes.</p>}
  </form>;
}
