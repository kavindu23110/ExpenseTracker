import { useMutation } from "@tanstack/react-query";
import { householdApi } from "./householdApi";

/** Signs the member out; the reload clears everything they had loaded and shows the sign-in page. */
export function useSignOut() {
  const { mutate, isPending } = useMutation({
    mutationFn: householdApi.logout,
    onSuccess: () => window.location.reload(),
    onError: (error) => window.alert(`You are still signed in. ${error.message}`),
  });
  return { signOut: () => mutate(), signingOut: isPending };
}
