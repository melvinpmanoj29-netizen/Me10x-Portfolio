export interface EditorField {
  key: string;
  label: string;
  type?: 'text' | 'textarea' | 'list' | 'number' | 'checkbox' | 'date' | 'url' | 'email' | 'image' | 'pdf' | 'category' | 'select';
  options?: string[];
  required?: boolean;
  max?: number;
}

export interface EditorDefinition {
  title: string;
  fields: EditorField[];
  create?: boolean;
  remove?: boolean;
}

const status: EditorField = { key: 'status', label: 'Publication', type: 'select', options: ['draft', 'published', 'archived'] };
const order: EditorField = { key: 'display_order', label: 'Display order', type: 'number' };

export const definitions: Record<string, EditorDefinition> = {
  categories: {
    title: 'Skill categories',
    fields: [
      { key: 'name', label: 'Name', required: true },
      order,
      status,
    ],
  },
  skills: {
    title: 'Skills',
    fields: [
      { key: 'name', label: 'Name', required: true },
      { key: 'category_id', label: 'Category', type: 'category' },
      { key: 'media_id', label: 'Technology icon', type: 'image' },
      { key: 'is_learning', label: 'Currently learning', type: 'checkbox' },
      order,
      status,
    ],
  },
  certificates: {
    title: 'Achievements & Certificates',
    fields: [
      { key: 'title', label: 'Title', required: true, max: 300 },
      { key: 'issuer', label: 'Issuing organisation', max: 300 },
      { key: 'description', label: 'Description', type: 'textarea' },
      { key: 'earned_date', label: 'Date earned', type: 'date' },
      { key: 'credential_id', label: 'Credential ID', max: 300 },
      { key: 'verification_url', label: 'Verification URL', type: 'url', max: 2048 },
      { key: 'media_id', label: 'Certificate image', type: 'image' },
      order,
      status,
    ],
  },
  contact: {
    title: 'Contact information',
    create: false,
    remove: false,
    fields: [
      { key: 'heading', label: 'Section heading', required: true },
      { key: 'description', label: 'Section description', type: 'textarea', max: 2000 },
      { key: 'email', label: 'Public email', type: 'email', max: 254 },
      { key: 'email_visible', label: 'Show email publicly', type: 'checkbox' },
      { key: 'phone', label: 'Public phone', max: 100 },
      { key: 'phone_visible', label: 'Show phone publicly', type: 'checkbox' },
      { key: 'whatsapp', label: 'WhatsApp number', max: 100 },
      { key: 'whatsapp_visible', label: 'Show WhatsApp publicly', type: 'checkbox' },
      { key: 'location', label: 'Location', max: 300 },
      { key: 'location_visible', label: 'Show location publicly', type: 'checkbox' },
      { key: 'availability', label: 'Availability', max: 300 },
    ],
  },
  social: {
    title: 'Social links',
    fields: [
      { key: 'platform', label: 'Platform', required: true, max: 100 },
      { key: 'label', label: 'Display label', required: true },
      { key: 'url', label: 'HTTPS URL', max: 2048 },
      order,
      status,
      { key: 'show_footer', label: 'Show in footer', type: 'checkbox' },
    ],
  },
  covers: {
    title: 'Project cover images',
    create: false,
    remove: false,
    fields: [
      { key: 'title', label: 'Project title', required: true, max: 300 },
      { key: 'cover_id', label: 'Cover image', type: 'image' },
    ],
  },
  services: {
    title: 'Freelance services',
    fields: [
      { key: 'title', label: 'Title', required: true, max: 300 },
      { key: 'description', label: 'Description', type: 'textarea' },
      order,
      status,
    ],
  },
  enquiries: {
    title: 'Enquiries',
    create: false,
    fields: [
      { key: 'status', label: 'Enquiry status', type: 'select', options: ['New', 'Read', 'In Progress', 'Replied', 'Closed'] },
      { key: 'notes', label: 'Internal notes', type: 'textarea' },
    ],
  },
};
