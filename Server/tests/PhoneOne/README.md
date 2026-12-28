# The first phone, as it went out

A copy of `src/Contracts` and `src/Client` with other namespaces (`PhoneOne.*`), so that the server of today can be tried with the phone of that day
(docs/273, `FrozenPhoneTests`). **Nothing here is ever edited**: a change here would change no phone, only hide what breaks on them.

- Until a build with the arena has left the house, the copy follows the sources: run the explicit test `FreezeThePhone` and commit.
- From that day on it stays. A later phone that matters gets a folder of its own (`PhoneTwo`).
