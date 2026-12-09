import { createContext, type ReactNode, useContext } from 'react';
import { oneOf, usePreference } from '../shared/storage/preferences';

export type FormDisplayMode = 'page' | 'drawer';

const isFormDisplayMode = oneOf<FormDisplayMode>('page', 'drawer');

type UiPreferencesContextValue = {
  formDisplayMode: FormDisplayMode;
  setFormDisplayMode: (mode: FormDisplayMode) => void;
  toggleFormDisplayMode: () => void;
};

const UiPreferencesContext = createContext<UiPreferencesContextValue>({
  formDisplayMode: 'page',
  setFormDisplayMode: () => {},
  toggleFormDisplayMode: () => {},
});

/** Form açılış modu (`tasko:v1:form.displayMode`); eski `tasko_form_display_mode` anahtarı ilk okumada taşınır. */
export function UiPreferencesProvider({ children }: { children: ReactNode }) {
  const [formDisplayMode, setFormDisplayMode] = usePreference<FormDisplayMode>('form.displayMode', 'page', isFormDisplayMode);

  const toggleFormDisplayMode = () => {
    setFormDisplayMode(current => (current === 'page' ? 'drawer' : 'page'));
  };

  return (
    <UiPreferencesContext.Provider value={{ formDisplayMode, setFormDisplayMode, toggleFormDisplayMode }}>
      {children}
    </UiPreferencesContext.Provider>
  );
}

export function useUiPreferences() {
  return useContext(UiPreferencesContext);
}
