import portrait from '../../../mypic2.jpeg';
import type { HomeData } from './homeService';

/** Visual development fallback only; production always reads published API content. */
export const developmentHome: HomeData = {
  profile: { full_name: 'Melvin P Manoj', brand_name: 'ME10X', headline: 'Full Stack Developer & Computer Science Engineering Student', tagline: 'Engineering with purpose. Designing with precision.', bio: 'Computer Science and Engineering student at Jyothi Engineering College, India.', availability: null, portrait_media_id: null, portrait_alt: 'Black-and-white portrait of Melvin P Manoj looking upward', portrait_visible: true, portrait_position_x: 50, portrait_position_y: 40, portrait_layout: 'editorial', portrait_preview_url: portrait },
  sections: [],
};
