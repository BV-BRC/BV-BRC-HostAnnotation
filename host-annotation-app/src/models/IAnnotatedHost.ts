
import { TaxonomyDB } from "../global/Types";

export interface IAnnotatedHost {
   ahID: number;
   bvbrcHostGroup: string;
   classCommonName: string;
   classScientificName: string;
   commonName: string;
   commonNameSynonyms: string;
   hostGroupID: number;
   hostID: number;
   hostText: string;
   lineage: string;
   rankName: string;
   scientificName: string;
   score: number;
   status: string;
   statusDetails: string;
   taxonomyDB: TaxonomyDB;
   taxonomyID: number;
}