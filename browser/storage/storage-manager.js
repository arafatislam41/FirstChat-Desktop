export async function saveCheckpoint(value){state.cursor=value}
export async function getCheckpoint(){return state.cursor}
export async function clearCheckpoint(){state.cursor=null}
export const state={cursor:null};
