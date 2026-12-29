

export class _LocalDataStorage {

   // Preserve the keys previously written by Capacitor Preferences on the web.
   private readonly keyPrefix = "CapacitorStorage.";

   // Get a JSON object persisted in browser storage.
   public async get<T>(key_: string): Promise<T> {

      const json = window.localStorage.getItem(this.keyPrefix + key_);
      if (!json) { return null; }

      return JSON.parse(json) as T;
   }

   // Remove a JSON object persisted in browser storage.
   public async remove(key_: string): Promise<void> {
      window.localStorage.removeItem(this.keyPrefix + key_);
   }

   // Add/replace a JSON object persisted in browser storage.
   public async set(key_: string, value_: any): Promise<void> {

      if (value_ === null || typeof (value_) === "undefined") { value_ = null; }

      const json = JSON.stringify(value_);

      window.localStorage.setItem(this.keyPrefix + key_, json);
   }

}

// Create a singleton instance of _LocalDataStorage.
export const LocalDataStorage = new _LocalDataStorage();
