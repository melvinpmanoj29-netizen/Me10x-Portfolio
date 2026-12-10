import { getHome } from './homeService';
import { getPublicItems } from './publicService';
import { getProjects, getProjectRelations } from '../projects/projectService';
import { contactInfo, socialLinks } from './contactService';
export async function buildResume() {
 const [home,skills,experience,education,achievements,projects,relations,contact,social]=await Promise.all([getHome(),getPublicItems('skills'),getPublicItems('experiences'),getPublicItems('education'),getPublicItems('achievements'),getProjects(),getProjectRelations(),contactInfo(),socialLinks()]);
 return {profile:home.profile,skills,experience,education,achievements,projects,relations,contact:contact.at(0),social};
}
export type ResumeData = Awaited<ReturnType<typeof buildResume>>;
